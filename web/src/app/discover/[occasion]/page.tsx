import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import { ExperienceCard, ExperienceGridSkeleton } from "@/components/experience-card";
import { OccasionCards } from "@/components/occasion-cards";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import { searchCatalogItems } from "@/lib/api/catalog";
import { getExperienceTags, getOccasions, listExperiences, type ExperienceFilters, type TagValue } from "@/lib/api/experiences";
import { getReleaseCalendar } from "@/lib/api/releases";
import { formatShortDate } from "@/lib/format";
import { getViewerLocation } from "@/lib/location";
import { isoDate, nativeFirst, releaseToItem } from "@/lib/release-items";

type Props = PageProps<"/discover/[occasion]">;

export async function generateMetadata(props: Props): Promise<Metadata> {
  const { occasion } = await props.params;
  const found = (await getOccasions()).find((o) => o.code === occasion);
  return found ? { title: found.name, description: found.tagline } : { title: "Not found" };
}

export default function DiscoverPage(props: Props) {
  return (
    <Suspense fallback={<DiscoverSkeleton />}>
      <Discover params={props.params} searchParams={props.searchParams} />
    </Suspense>
  );
}

const settings = [
  { code: "atHome", name: "At home" },
  { code: "out", name: "Going out" },
] as const;

function one(value: string | string[] | undefined): string | undefined {
  return typeof value === "string" && value ? value : undefined;
}

async function Discover({ params, searchParams }: Pick<Props, "params" | "searchParams">) {
  const [{ occasion: code }, query, location] = await Promise.all([params, searchParams, getViewerLocation()]);
  const [occasions, tags] = await Promise.all([getOccasions(), getExperienceTags()]);
  const occasion = occasions.find((o) => o.code === code);
  if (!occasion) notFound();

  // Only known values reach the API; anything else is ignored rather than shown as an error.
  const setting = settings.find((s) => s.code === one(query.setting))?.code;
  const goodFor = tags.goodFor.find((g) => g.code === one(query.goodFor))?.code;
  const category = tags.categories.find((c) => c.code === one(query.category))?.code;
  const active = { setting, goodFor, category };
  const filters: ExperienceFilters = { occasion: occasion.code, country: location.country, ...active, pageSize: 24 };
  const result = await listExperiences(filters);

  const hrefWith = (key: keyof typeof active, value: string | undefined) => {
    const next = new URLSearchParams();
    for (const [k, v] of Object.entries({ ...active, [key]: value })) if (v) next.set(k, v);
    const qs = next.toString();
    return `/discover/${occasion.code}${qs ? `?${qs}` : ""}`;
  };
  const anyFilter = Object.values(active).some(Boolean);
  const place = location.city ? `${location.city}, ${location.countryName}` : location.countryName;

  return (
    <div className="space-y-8">
      <nav className="text-sm text-muted">
        <Link href="/" className="hover:text-accent">
          ← Home
        </Link>
      </nav>

      <header className="space-y-2">
        <h1 className="text-3xl font-semibold tracking-tight">{occasion.name}</h1>
        <p className="text-muted">{occasion.tagline}</p>
        <p className="text-xs text-muted">
          Ideas that work in {place}. Times and costs are typical estimates; Quest doesn&apos;t list venues, hours or prices until it has a
          licensed source for them.
        </p>
      </header>

      <section aria-label="Refine" className="space-y-3">
        <ChipGroup label="Where" values={settings} current={setting} href={(v) => hrefWith("setting", v)} />
        <ChipGroup label="With" values={tags.goodFor} current={goodFor} href={(v) => hrefWith("goodFor", v)} />
        <ChipGroup label="Into" values={tags.categories} current={category} href={(v) => hrefWith("category", v)} />
      </section>

      {result.items.length === 0 ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">No ideas match all of those.</p>
          {anyFilter && (
            <Link href={`/discover/${occasion.code}`} className="mt-2 inline-block text-sm text-accent hover:underline">
              Clear the filters
            </Link>
          )}
        </div>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {result.items.map((e) => (
            <li key={e.id}>
              <ExperienceCard experience={e} occasion={occasion.code} />
            </li>
          ))}
        </ul>
      )}

      {occasion.code === "movie-night" && (
        <Suspense fallback={<TitleRowSkeleton rows={2} />}>
          <MovieRows />
        </Suspense>
      )}

      <section aria-labelledby="other-occasions" className="space-y-3 border-t border-border pt-8">
        <h2 id="other-occasions" className="text-lg font-semibold tracking-tight">
          Something else?
        </h2>
        <OccasionCards occasions={occasions} current={occasion.code} />
      </section>
    </div>
  );
}

function ChipGroup({
  label,
  values,
  current,
  href,
}: {
  label: string;
  values: readonly TagValue[];
  current: string | undefined;
  href: (value: string | undefined) => string;
}) {
  return (
    <div className="flex flex-wrap items-center gap-2">
      <span className="w-12 shrink-0 text-xs font-medium uppercase tracking-wide text-muted">{label}</span>
      {values.map((v) => {
        const on = v.code === current;
        return (
          <Link
            key={v.code}
            href={href(on ? undefined : v.code)}
            aria-pressed={on}
            scroll={false}
            className={`rounded-full border px-3 py-1 text-sm transition ${
              on ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent hover:text-accent"
            }`}
          >
            {v.name}
          </Link>
        );
      })}
    </div>
  );
}

/** Movie night: real titles to pick from, in theatres (per-country release dates) and popular in the viewer's language. */
async function MovieRows() {
  await connection();
  const location = await getViewerLocation();
  const { country, countryName, language } = location;
  const [nowPlaying, popular] = await Promise.all([
    getReleaseCalendar({ country, channel: "theatrical", from: isoDate(-42), to: isoDate(), order: "desc", pageSize: 60 }),
    searchCatalogItems({ language, releasedTo: isoDate(), sort: "popularity", pageSize: 16 }),
  ]);
  const now = nativeFirst(language, nowPlaying.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, 16);
  const picks = popular.ok ? popular.data.items : [];

  return (
    <div className="space-y-10">
      {now.length > 0 && (
        <TitleRow
          title={`On the big screen in ${countryName}`}
          subtitle="Released in cinemas in the last six weeks; check the cinema's own site for showtimes"
          href={`/releases?country=${country}&when=now`}
          items={now}
        />
      )}
      {picks.length > 0 && (
        <TitleRow
          title={`Popular in ${location.languageName}`}
          subtitle="Open a title to see where it's streaming in your country"
          href={`/browse?language=${language}`}
          items={picks}
        />
      )}
    </div>
  );
}

function DiscoverSkeleton() {
  return (
    <div className="space-y-8">
      <div className="h-24 animate-pulse rounded-xl bg-surface" />
      <ExperienceGridSkeleton />
    </div>
  );
}
