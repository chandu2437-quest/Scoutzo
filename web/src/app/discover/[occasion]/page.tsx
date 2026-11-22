import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import { ExperienceCard, ExperienceGridSkeleton } from "@/components/experience-card";
import { FilterMenu } from "@/components/filter-menu";
import { OccasionCards } from "@/components/occasion-cards";
import { TimeZoneSync } from "@/components/time-zone-sync";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import { searchCatalogItems } from "@/lib/api/catalog";
import { recommend } from "@/lib/api/discovery";
import { getExperienceTags, getOccasions } from "@/lib/api/experiences";
import { getReleaseCalendar } from "@/lib/api/releases";
import { formatShortDate } from "@/lib/format";
import { getViewerTime } from "@/lib/local-time";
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

/** Budget chips: the most the viewer wants to spend, as a cost level (estimates, never prices). */
const budgets = [
  { code: "free", name: "Free" },
  { code: "low", name: "Low cost" },
  { code: "medium", name: "Up to mid-range" },
] as const;

/** Time chips: how long the viewer has, in minutes. */
const times = [
  { code: "60", name: "Up to 1 h" },
  { code: "120", name: "Up to 2 h" },
  { code: "180", name: "Up to 3 h" },
] as const;

type Chip = { code: string; name: string };

function one(value: string | string[] | undefined): string | undefined {
  return typeof value === "string" && value ? value : undefined;
}

async function Discover({ params, searchParams }: Pick<Props, "params" | "searchParams">) {
  const [{ occasion: code }, query, location] = await Promise.all([params, searchParams, getViewerLocation()]);
  const [occasions, tags, time] = await Promise.all([getOccasions(), getExperienceTags(), getViewerTime(location.country)]);
  const occasion = occasions.find((o) => o.code === code);
  if (!occasion) notFound();

  // Only known values reach the API; anything else is ignored rather than shown as an error.
  const setting = settings.find((s) => s.code === one(query.setting))?.code;
  const goodFor = tags.goodFor.find((g) => g.code === one(query.goodFor))?.code;
  const budget = budgets.find((b) => b.code === one(query.budget))?.code;
  const minutes = times.find((m) => m.code === one(query.time))?.code;
  const requested = (one(query.into) ?? one(query.category) ?? "").split(",");
  const into = tags.categories.filter((c) => requested.includes(c.code)).map((c) => c.code);

  const result = await recommend({
    occasion: occasion.code,
    country: location.country,
    timeZone: time.browserZone,
    setting: setting ?? null,
    goodFor: goodFor ?? null,
    maxCost: budget ?? null,
    maxMinutes: minutes ? Number(minutes) : null,
    interests: into.length > 0 ? into : null,
    limit: 24,
  });

  const state = { setting, goodFor, budget, time: minutes, into: into.join(",") || undefined };
  const hrefWith = (key: keyof typeof state, value: string | undefined) => {
    const next = new URLSearchParams();
    for (const [k, v] of Object.entries({ ...state, [key]: value })) if (v) next.set(k, v);
    const qs = next.toString();
    return `/discover/${occasion.code}${qs ? `?${qs}` : ""}`;
  };
  const toggleInterest = (c: string) => {
    const list = into.includes(c) ? into.filter((x) => x !== c) : [...into, c];
    return hrefWith("into", list.join(",") || undefined);
  };
  const anyFilter = Object.values(state).some(Boolean);
  const single = (key: keyof typeof state, current: string | undefined) => (c: string) => hrefWith(key, c === current ? undefined : c);

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <TimeZoneSync current={time.browserZone} />
      <nav className="text-sm text-muted">
        <Link href="/" className="hover:text-accent">
          ← Home
        </Link>
      </nav>

      <header className="flex items-center gap-2">
        <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">{occasion.name}</h1>
        {/* The small print (what was assumed, where places come from) stays one tap away instead of three lines. */}
        {result && (
          <details className="group relative">
            <summary
              aria-label="How these ideas are picked"
              className="grid size-9 cursor-pointer list-none place-items-center rounded-full border border-border text-xs text-muted hover:border-accent hover:text-accent [&::-webkit-details-marker]:hidden"
            >
              i
            </summary>
            <ul className="absolute top-full left-0 z-20 mt-1.5 w-[min(20rem,calc(100vw-2rem))] space-y-1 rounded-xl border border-border bg-bg p-3 text-xs text-muted shadow-lg">
              <li className="font-medium text-fg">{occasion.tagline}</li>
              {result.assumptions.map((a) => (
                <li key={a}>{a}</li>
              ))}
              <li>{result.places.note}</li>
            </ul>
          </details>
        )}
      </header>

      {/* One line: Filters (where, with whom, budget, time) and the interests as a sideways-scrolling row. */}
      <section aria-label="Refine" className="flex items-center gap-2">
        <FilterMenu active={[setting, goodFor, budget, minutes].filter(Boolean).length} align="left">
          <div className="w-full space-y-2.5">
            <ChipGroup label="Where" values={settings} isOn={(c) => c === setting} href={single("setting", setting)} />
            <ChipGroup label="With" values={tags.goodFor} isOn={(c) => c === goodFor} href={single("goodFor", goodFor)} />
            <ChipGroup label="Budget" values={budgets} isOn={(c) => c === budget} href={single("budget", budget)} />
            {/* Vacation ideas span days, so an hours filter would only hide nothing or everything. */}
            {occasion.code !== "vacation" && <ChipGroup label="Time" values={times} isOn={(c) => c === minutes} href={single("time", minutes)} />}
            {anyFilter && (
              <Link href={`/discover/${occasion.code}`} scroll={false} className="block text-xs text-accent hover:underline">
                Clear all
              </Link>
            )}
          </div>
        </FilterMenu>
        <div className="-mr-4 flex min-w-0 flex-1 items-center gap-1.5 overflow-x-auto pr-4 pb-0.5 [scrollbar-width:none] sm:-mr-6 sm:pr-6">
          {/* What's applied from the menu, removable right here. */}
          {[
            { key: "setting" as const, label: settings.find((s) => s.code === setting)?.name },
            { key: "goodFor" as const, label: tags.goodFor.find((g) => g.code === goodFor)?.name },
            { key: "budget" as const, label: budgets.find((b) => b.code === budget)?.name },
            { key: "time" as const, label: times.find((m) => m.code === minutes)?.name },
          ]
            .filter((a) => a.label)
            .map((a) => (
              <Link
                key={a.key}
                href={hrefWith(a.key, undefined)}
                scroll={false}
                aria-label={`Remove ${a.label}`}
                className="inline-flex h-9 shrink-0 items-center gap-1 rounded-full bg-accent px-3 text-[13px] font-medium whitespace-nowrap text-accent-fg"
              >
                {a.label} <span aria-hidden>×</span>
              </Link>
            ))}
          {tags.categories.map((c) => {
            const on = into.includes(c.code);
            return (
              <Link
                key={c.code}
                href={toggleInterest(c.code)}
                aria-pressed={on}
                scroll={false}
                className={`inline-flex h-9 shrink-0 items-center rounded-full border px-3.5 text-[13px] whitespace-nowrap transition ${
                  on ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent hover:text-accent"
                }`}
              >
                {c.name}
              </Link>
            );
          })}
        </div>
      </section>

      {!result ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">Ideas couldn&apos;t be loaded right now.</p>
          <p className="mt-1 text-sm text-muted">Please try again in a moment.</p>
        </div>
      ) : result.results.length === 0 ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">No ideas match all of those.</p>
          {anyFilter && (
            <Link href={`/discover/${occasion.code}`} className="mt-2 inline-block text-sm text-accent hover:underline">
              Clear the filters
            </Link>
          )}
        </div>
      ) : (
        <>
          <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {result.results.map((r) => (
              <li key={r.experience.id}>
                <ExperienceCard experience={r.experience} occasion={occasion.code} reasons={r.matchReasons} saved={r.isSaved} />
              </li>
            ))}
          </ul>
          {result.excludedCount > 0 && (
            <p className="text-sm text-muted">
              {result.excludedCount} more {result.excludedCount === 1 ? "idea doesn't" : "ideas don't"} fit your filters.{" "}
              <Link href={`/discover/${occasion.code}`} className="text-accent hover:underline">
                Clear the filters
              </Link>
            </p>
          )}
        </>
      )}

      {occasion.code === "movie-night" && (
        <Suspense fallback={<TitleRowSkeleton rows={2} />}>
          <MovieRows />
        </Suspense>
      )}

      <section aria-labelledby="other-occasions" className="space-y-3 border-t border-border pt-6">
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
  isOn,
  href,
}: {
  label: string;
  values: readonly Chip[];
  isOn: (code: string) => boolean;
  href: (code: string) => string;
}) {
  return (
    <div className="flex flex-wrap items-center gap-1.5">
      <span className="w-full text-[11px] font-medium uppercase tracking-wide text-muted">{label}</span>
      {values.map((v) => {
        const on = isOn(v.code);
        return (
          <Link
            key={v.code}
            href={href(v.code)}
            aria-pressed={on}
            scroll={false}
            className={`inline-flex h-9 items-center rounded-full border px-3.5 text-[13px] transition ${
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
    <div className="flex flex-col gap-4 sm:gap-6">
      {now.length > 0 && (
        <TitleRow
          title={`On the big screen in ${countryName}`}
          tag="Last 6 weeks"
          hint="Released in cinemas in the last six weeks; check the cinema's own site for showtimes"
          href={`/releases?country=${country}&when=now`}
          items={now}
        />
      )}
      {picks.length > 0 && (
        <TitleRow
          title={`Popular in ${location.languageName}`}
          tag="Popular"
          hint="Open a title to see where it's streaming in your country"
          href={`/browse?language=${language}`}
          items={picks}
        />
      )}
    </div>
  );
}

function DiscoverSkeleton() {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <div className="h-8 animate-pulse rounded-full bg-surface" />
      <ExperienceGridSkeleton />
    </div>
  );
}
