import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { AddToPlanSlot } from "@/components/add-to-plan-slot";
import { IdeaPlaces } from "@/components/idea-places";
import { RememberSearch } from "@/components/remember-search";
import { SaveButton } from "@/components/save-button";
import { ExperiencePlanner } from "@/components/experience-planner";
import { getExperience, getExperienceTags, getOccasions, getTemplateForIdea } from "@/lib/api/experiences";
import { getViewerTime } from "@/lib/local-time";
import { getNowShowing } from "@/lib/api/discovery";
import { getCatalogItem } from "@/lib/api/catalog";
import { getCurrentUser, sessionFetch, type CollectionMembership } from "@/lib/api/session";
import { costLabel, durationLabel } from "@/lib/experience-format";
import { getViewerLocation } from "@/lib/location";
import { getMyPreferences, getPreferenceChoices } from "@/lib/api/preferences";
import { experiencePhoto, withReferral } from "@/lib/photos";

type Props = PageProps<"/experiences/[id]">;

export async function generateMetadata(props: Props): Promise<Metadata> {
  const { id } = await props.params;
  const details = await getExperience(id);
  return details ? { title: details.experience.title, description: details.experience.summary } : { title: "Not found" };
}

export default function ExperiencePage(props: Props) {
  return (
    <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading idea" />}>
      <ExperienceContent params={props.params} searchParams={props.searchParams} />
    </Suspense>
  );
}

async function ExperienceContent({ params, searchParams }: Pick<Props, "params" | "searchParams">) {
  const [{ id }, query, location] = await Promise.all([params, searchParams, getViewerLocation()]);
  const [details, occasions, tags] = await Promise.all([getExperience(id), getOccasions(), getExperienceTags()]);
  if (!details) notFound();
  const { experience: e } = details;
  // Ideas with a planning template can be turned into real itineraries (experience engine).
  const template = await getTemplateForIdea(e.slug);

  const from = occasions.find((o) => o.code === query.from);
  const names = new Map([...tags.categories, ...tags.goodFor, ...occasions].map((t) => [t.code, t.name]));
  const duration = durationLabel(e.durationMinutes);
  const cost = costLabel(e.costLevel);
  const isMovie = e.categories.includes("movies");
  const photo = experiencePhoto(e);

  const signedIn = (await getCurrentUser()) !== null;
  // Restaurant ideas (the API narrows only searches that name a restaurant) offer cuisines, the viewer's favourites first.
  const templateTakesCuisine = !!template?.steps.some((s) => /\brestaurants?\b/i.test(s.placeSearch ?? ""));
  const takesCuisine =
    templateTakesCuisine || [e.placeSearch ?? "", ...e.steps.map((s) => s.placeSearch)].some((s) => /\brestaurants?\b/i.test(s));
  const atHome = template?.setting === "atHome";
  const [choices, preferences] = takesCuisine || atHome ? await Promise.all([getPreferenceChoices(), getMyPreferences()]) : [null, null];

  return (
    <article className="space-y-5">
      {/* One compact header row: the places are what matter here. */}
      <header className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0 max-w-3xl">
          <p className="text-xs text-muted">
            <Link href={from ? `/discover/${from.code}` : "/"} className="hover:text-accent">
              ← {from ? from.name : "Home"}
            </Link>
          </p>
          <h1 className="text-xl font-semibold tracking-tight sm:text-2xl">{e.title}</h1>
          <p className="truncate text-sm text-muted">
            {[e.summary, duration ? `${duration} (typical)` : null, cost ? `${cost} (estimate)` : null].filter(Boolean).join(" · ")}
          </p>
        </div>
        <Suspense fallback={<div className="h-10 w-28 animate-pulse rounded-lg bg-surface-2" />}>
          <div className="flex flex-wrap items-start gap-3">
            <SaveSection experienceId={e.id} />
            <AddToPlanSlot item={{ type: "experience", id: e.id }} occasion={from?.code ?? e.occasions[0] ?? null} returnTo={`/experiences/${e.id}`} />
          </div>
        </Suspense>
      </header>

      {signedIn && <RememberSearch kind="idea" value={e.id} label={e.title} />}
      {template && location.city && (
        <ExperiencePlanner
          template={{
            slug: template.slug,
            name: template.name,
            description: template.description,
            takesCuisine: templateTakesCuisine,
            atHome,
          }}
          country={location.country}
          dates={await planDates(location.country)}
          defaultPeople={2}
          films={
            template.steps.some((s) => s.kind === "screening")
              ? await filmsFor(location.country, location.city, query.title)
              : atHome
                ? await wantedFilm(query.title)
                : []
          }
          initial={linkChoices(query)}
          genres={atHome ? (choices?.movieGenres ?? []) : []}
          cuisines={choices?.cuisines ?? []}
          favouriteCuisines={preferences?.cuisines ?? []}
          signedIn={signedIn}
        />
      )}
      {e.placeSearch ? (
        <IdeaPlaces
          experienceId={e.id}
          ideaTitle={e.title}
          occasion={from?.code ?? e.occasions[0] ?? null}
          country={location.country}
          city={location.city ?? null}
          steps={e.steps}
          signedIn={signedIn}
          cuisines={choices?.cuisines ?? []}
          favouriteCuisines={preferences?.cuisines ?? []}
          showPairings={!(template && location.city)}
        />
      ) : (
        <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
          You can do this at home or anywhere, so there&apos;s no particular place to pick.
        </p>
      )}

      <section aria-labelledby="about" className="grid gap-6 border-t border-border pt-6 lg:grid-cols-[1fr_18rem]">
        <div className="space-y-4">
          <h2 id="about" className="text-lg font-semibold tracking-tight">
            About this idea
          </h2>
          <p className="max-w-3xl leading-relaxed">{details.description}</p>
          {isMovie && (
            <div className="flex flex-wrap gap-3">
              <Link href="/releases?when=now" className="rounded-lg border border-border px-4 py-2 text-sm hover:border-accent">
                What&apos;s in theatres →
              </Link>
              <Link href="/browse" className="rounded-lg border border-border px-4 py-2 text-sm hover:border-accent">
                Find something to stream →
              </Link>
            </div>
          )}
          <p className="text-xs text-muted">
            {details.isEditorial
              ? "A Scoutzo idea, not a specific venue; places come from a licensed places provider, with their source."
              : `From ${details.source.provider}, updated ${new Date(details.source.updatedAt).toLocaleDateString("en")}.`}
            {photo && (
              <>
                {" "}
                Card photo by{" "}
                <a href={withReferral(photo.photographerUrl)} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
                  {photo.photographer}
                </a>{" "}
                on{" "}
                <a href={withReferral(photo.pageUrl)} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
                  {photo.provider}
                </a>
                .
              </>
            )}
          </p>
        </div>

        <aside className="space-y-4 rounded-xl border border-border bg-surface p-5 text-sm">
          {details.price && (
            <Fact label="Price">
              {details.price.min ?? "?"}–{details.price.max ?? "?"} {details.price.currency}
            </Fact>
          )}
          <Fact label="Good for">{e.goodFor.map((g) => names.get(g) ?? g).join(", ")}</Fact>
          <div>
            <p className="text-xs font-medium uppercase tracking-wide text-muted">Occasions</p>
            <ul className="mt-2 flex flex-wrap gap-2">
              {e.occasions.map((o) => (
                <li key={o}>
                  <Link href={`/discover/${o}`} className="block rounded-full border border-border px-3 py-1 text-xs hover:border-accent">
                    {names.get(o) ?? o}
                  </Link>
                </li>
              ))}
            </ul>
          </div>
          <div>
            <p className="text-xs font-medium uppercase tracking-wide text-muted">Categories</p>
            <p className="mt-1">{e.categories.map((c) => names.get(c) ?? c).join(", ")}</p>
          </div>
        </aside>
      </section>
    </article>
  );
}

function one(value: string | string[] | undefined): string | null {
  return typeof value === "string" ? value : null;
}

/** Choices from a "Plan it" link, each checked; anything unexpected is dropped. */
function linkChoices(query: Awaited<Props["searchParams"]>) {
  const date = one(query.date);
  const start = one(query.start);
  const title = one(query.title);
  const people = Number(one(query.people));
  return {
    date: date && /^\d{4}-\d{2}-\d{2}$/.test(date) ? date : null,
    start: start && /^([01]\d|2[0-3]):[0-5]\d$/.test(start) ? start : null,
    titleId: title && /^[0-9a-f-]{36}$/i.test(title) ? title : null,
    people: Number.isInteger(people) && people >= 1 && people <= 20 ? people : null,
    autoStart: one(query.plan) === "1",
  };
}

/** Films showing nearby (cached an hour per city), plus one a link asked for (e.g. from its title page). */
async function filmsFor(country: string, city: string, wanted: string | string[] | undefined) {
  const showing = (await getNowShowing(country, city))?.titles.map((t) => ({ id: t.id, title: t.title })) ?? [];
  const id = one(wanted);
  if (id && /^[0-9a-f-]{36}$/i.test(id) && !showing.some((f) => f.id === id)) {
    const item = await getCatalogItem(id);
    if (item?.kind === "movie") showing.unshift({ id: item.id, title: item.title });
  }
  return showing;
}

/** At home: the film a link asked for (e.g. from its page), so the planner can show it and offer "any film" instead. */
async function wantedFilm(wanted: string | string[] | undefined) {
  const id = one(wanted);
  if (!id || !/^[0-9a-f-]{36}$/i.test(id)) return [];
  const item = await getCatalogItem(id);
  return item?.kind === "movie" ? [{ id: item.id, title: item.title }] : [];
}

/** Today and the next 6 days (the forecast range) in the viewer's zone. */
async function planDates(country: string): Promise<{ value: string; label: string }[]> {
  const { timeZone } = await getViewerTime(country);
  const now = Date.now();
  return Array.from({ length: 7 }, (_, i) => {
    const at = new Date(now + i * 86_400_000);
    const value = new Intl.DateTimeFormat("en-CA", { timeZone, year: "numeric", month: "2-digit", day: "2-digit" }).format(at);
    const label =
      i === 0
        ? "Today"
        : i === 1
          ? "Tomorrow"
          : `${new Intl.DateTimeFormat("en-US", { timeZone, weekday: "short" }).format(at)} ${Number(value.slice(8))}`;
    return { value, label };
  });
}

function Fact({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div>
      <p className="text-xs font-medium uppercase tracking-wide text-muted">{label}</p>
      <p className="mt-1">{children}</p>
    </div>
  );
}

async function SaveSection({ experienceId }: { experienceId: string }) {
  const user = await getCurrentUser();
  const item = { type: "experience", id: experienceId } as const;
  const returnTo = `/experiences/${experienceId}`;
  if (!user) return <SaveButton item={item} returnTo={returnTo} initial={null} />;
  const result = await sessionFetch<CollectionMembership[]>(`/api/collections/membership?itemType=experience&itemId=${experienceId}`);
  return <SaveButton item={item} returnTo={returnTo} initial={result.ok ? result.data : null} />;
}
