import Link from "next/link";
import { planLink } from "@/lib/plan-link";
import { connection } from "next/server";
import { Suspense } from "react";
import { ExperienceCard } from "@/components/experience-card";
import { ChooseCityButton } from "@/components/choose-city-button";
import { WeatherAlertLoader, WeatherBadgeLoader } from "@/components/weather-line";
import { HomeIdeas, type HomeIdea } from "@/components/home-ideas";
import { HomePlaces } from "@/components/home-places";
import { ItemCard } from "@/components/item-card";
import { OccasionGrid } from "@/components/occasion-grid";
import { ScrollRow } from "@/components/scroll-row";
import { TimeZoneSync } from "@/components/time-zone-sync";
import { TitleRowSkeleton } from "@/components/title-row";
import { PosterPanel } from "@/components/poster-panel";
import { SeasonalHome } from "@/components/seasonal-home";
import { getNowShowing, recommend } from "@/lib/api/discovery";
import { getOccasions, getPlannableIdeas, listExperiences, type ExperienceSummary } from "@/lib/api/experiences";
import { listPlans } from "@/lib/api/plans";
import { withPreferredLanguages } from "@/lib/api/preferences";
import { getReleaseCalendar } from "@/lib/api/releases";
import { getCurrentUser, sessionFetch, type CollectionDetails, type CollectionSummary } from "@/lib/api/session";
import { costLabel, durationLabel } from "@/lib/experience-format";
import { formatShortDate } from "@/lib/format";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";
import { formatDateRange, formatTime } from "@/lib/plan-format";
import { experiencePhoto } from "@/lib/photos";
import { combineInCinemas, isoDate, nativeFirst, releaseToItem, showingToItem } from "@/lib/release-items";

/** "In theatres": cinema releases in the viewer's country within this many days. */
const nowPlayingDays = 42;
/** "New on OTT": digital releases in the viewer's country within this many days. */
const newOnOttDays = 60;
const streamingSoonDays = 60;

/**
 * Home answers "what should I do now?" (UX plan, phase 1): a short headline with the seven occasions as one-tap tiles,
 * your next plan, three complete ideas for this time of day (the first planned with real places nearby), food and things
 * to do nearby, and one tabbed movie row. Everything else lives on its own page.
 */
export default function HomePage() {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <Suspense fallback={null}>
        <SeasonalHome />
      </Suspense>
      <Suspense fallback={<div className="h-52 animate-pulse rounded-2xl bg-surface" />}>
        <Welcome />
      </Suspense>
      <Suspense fallback={null}>
        <NextPlan />
      </Suspense>
      <Suspense fallback={<IdeasSkeleton />}>
        <Ideas />
      </Suspense>
      <Suspense fallback={<div className="h-80 animate-pulse rounded-2xl bg-surface" />}>
        <NearbyNow />
      </Suspense>
      <Suspense fallback={<TitleRowSkeleton rows={1} />}>
        <Watch />
      </Suspense>
      <Suspense fallback={null}>
        <SavedForLater />
      </Suspense>
    </div>
  );
}

/** A two-stop idea for the hour of day; the first idea card plans it with real places nearby. */
function ideaForHour(hour: number): string {
  if (hour >= 5 && hour < 11) return "market-and-brunch";
  if (hour >= 11 && hour < 17) return "activity-then-food";
  if (hour >= 17 && hour < 22) return "dinner-and-a-movie";
  return "dessert-and-a-walk";
}

function greetingFor(hour: number): string {
  if (hour >= 5 && hour < 12) return "Good morning";
  if (hour >= 12 && hour < 17) return "Good afternoon";
  if (hour >= 17 && hour < 22) return "Good evening";
  return "Up late";
}

function partOfDay(hour: number): string {
  if (hour >= 5 && hour < 12) return "morning";
  if (hour >= 12 && hour < 17) return "afternoon";
  if (hour >= 17 && hour < 22) return "evening";
  return "night";
}

/** Weekends get weekend ideas; any other day, ideas for today. */
function occasionFor(weekday: number): string {
  return weekday === 0 || weekday === 6 ? "weekend" : "tonight";
}

/** Greeting, headline and the occasions. Also keeps the browser's time zone cookie in sync. */
async function Welcome() {
  await connection();
  const location = await getViewerLocation();
  const [time, user, occasions] = await Promise.all([getViewerTime(location.country), getCurrentUser(), getOccasions()]);
  const name = user?.firstName ?? user?.displayName;
  const where = location.city ?? location.countryName;
  const weatherAt = { country: location.country, region: location.region, city: location.city, timeZone: time.browserZone };
  return (
    <section
      aria-labelledby="welcome"
      className="hero space-y-4 rounded-3xl p-4 ring-1 ring-accent/20 sm:p-6"
    >
      {/* Decoration only: soft colour blobs behind the panel. */}
      <div aria-hidden className="hero-glow">
        <i />
        <i />
        <i />
        <i />
      </div>
      <TimeZoneSync current={time.browserZone} />
      <div className="space-y-1">
        <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-fg/80">
          <span>
            {greetingFor(time.hour)}
            {name ? `, ${name}` : ""} · {time.label} · {where}
            {time.browserZone ? "" : ` (assuming ${time.timeZone.replace(/_/g, " ")} time)`}
          </span>
          {/* Weather beside the city, details in a popover; loads on its own so it never holds up the panel. */}
          <Suspense fallback={null}>
            <WeatherBadgeLoader {...weatherAt} />
          </Suspense>
        </div>
        {/* Official warnings (freeze, flood, heat…) highlighted under the greeting. */}
        <Suspense fallback={null}>
          <WeatherAlertLoader {...weatherAt} />
        </Suspense>
        <h1 id="welcome" className="text-gradient w-fit text-[2rem] leading-tight font-bold tracking-tight sm:text-5xl">
          Make your free time count.
        </h1>
        <p className="text-base text-fg/80">What are you in the mood for?</p>
      </div>
      {occasions.length > 0 && <OccasionGrid occasions={occasions} />}
      {/* Without a city we can't show anything nearby: one clear way to fix that, and general ideas meanwhile. */}
      {!location.city && <ChooseCityButton />}
    </section>
  );
}

/** Three complete ideas for this time of day: the two-stop idea for the hour first, then the best matches for today. */
async function Ideas() {
  await connection();
  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  const occasion = occasionFor(time.weekday);
  const [all, picks, plannable] = await Promise.all([
    listExperiences({ pageSize: 100 }),
    recommend({ occasion, country: location.country, timeZone: time.browserZone, limit: 8 }),
    getPlannableIdeas(location.country),
  ]);
  const plannableIds = new Set(plannable.map((p) => p.ideaId));
  const combination = all.items.find((e) => e.slug === ideaForHour(time.hour));
  const others = (picks?.results ?? []).map((r) => r.experience).filter((e) => e.id !== combination?.id);
  const chosen = [...(combination ? [combination] : []), ...others].slice(0, 3);

  const ideas: HomeIdea[] = chosen.map((e: ExperienceSummary) => ({
    id: e.id,
    title: e.title,
    summary: e.summary,
    occasion: e.occasions.includes(occasion) ? occasion : (e.occasions[0] ?? occasion),
    facts: [durationLabel(e.durationMinutes), costLabel(e.costLevel)].filter((f): f is string => !!f),
    photo: experiencePhoto(e)?.src ?? null,
    planNearby: e.id === combination?.id,
    // Ideas the engine can plan open straight into planning when there's a city (one tap, real times).
    href:
      location.city && plannableIds.has(e.id)
        ? planLink(e.id, { from: e.occasions.includes(occasion) ? occasion : (e.occasions[0] ?? occasion) })
        : null,
  }));
  const part = partOfDay(time.hour);
  return <HomeIdeas when={part === "night" ? "Tonight" : `This ${part}`} ideas={ideas} country={location.country} city={location.city ?? null} />;
}

function IdeasSkeleton() {
  return (
    <div className="space-y-2" aria-label="Loading ideas">
      <div className="h-6 w-48 animate-pulse rounded bg-surface-2" />
      <div className="flex gap-3 overflow-hidden sm:grid sm:grid-cols-3 sm:gap-4">
        {[0, 1, 2].map((i) => (
          <div key={i} className="aspect-[4/3] w-[78%] shrink-0 animate-pulse rounded-2xl bg-surface sm:w-auto" />
        ))}
      </div>
    </div>
  );
}

/** Signed in: the next upcoming plan (or a draft to finish) as one highlighted strip. */
async function NextPlan() {
  const upcoming = await listPlans("upcoming");
  const plan = upcoming[0] ?? (await listPlans("drafts"))[0];
  if (!plan) return null;
  const when = [formatDateRange(plan.startDate, plan.endDate), plan.nextItem?.startsAt ? `${formatTime(plan.nextItem.startsAt)} ${plan.nextItem.title}` : null]
    .filter(Boolean)
    .join(" · ");
  return (
    <Link
      href={`/plans/${plan.id}`}
      className="flex items-center gap-3 rounded-xl border border-accent/30 bg-accent/5 px-4 py-3 transition hover:border-accent"
    >
      <span className="shrink-0 rounded-md bg-accent px-2 py-0.5 text-xs font-semibold text-accent-fg">{upcoming[0] ? "Next up" : "Draft"}</span>
      <span className="min-w-0 flex-1 truncate text-sm">
        <span className="font-semibold">{plan.title}</span>
        {when && <span className="text-muted"> · {when}</span>}
        <span className="text-muted"> · {plan.itemCount} {plan.itemCount === 1 ? "stop" : "stops"}</span>
      </span>
      <span className="shrink-0 text-sm text-muted">Open →</span>
    </Link>
  );
}

/** Food and things to do nearby; each panel fetches its places only when scrolled into view. */
async function NearbyNow() {
  const location = await getViewerLocation();
  return <HomePlaces country={location.country} />;
}

/** New on streaming and recent cinema releases, side by side (spec figure), then what is coming to streaming; all from real per-country release dates. */
async function Watch() {
  await connection();
  const location = await withPreferredLanguages(await getViewerLocation());
  const { country, countryName, language } = location;
  const today = isoDate();
  const [theatres, ott, ottSoon, showing] = await Promise.all([
    getReleaseCalendar({ country, channel: "theatrical", from: isoDate(-nowPlayingDays), to: today, order: "desc", pageSize: 40 }),
    getReleaseCalendar({ country, channel: "ott", from: isoDate(-newOnOttDays), to: today, order: "desc", pageSize: 40 }),
    getReleaseCalendar({ country, channel: "ott", from: isoDate(1), to: isoDate(streamingSoonDays), order: "asc", pageSize: 40 }),
    getNowShowing(country, location.city),
  ]);
  // Combined by availability: showing near the viewer (showtimes provider) first, then TMDB's recent release dates.
  const nearby = (showing?.titles ?? []).map((t) => showingToItem(t, "Near you"));
  const inTheatres = combineInCinemas(
    language,
    nearby,
    theatres.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate))),
  ).slice(0, 10);
  const newOnOtt = nativeFirst(language, ott.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, 10);
  // Soonest first; on the same day the viewer's language leads. These are announced dates and may change.
  const comingToOtt = [...ottSoon.items]
    .sort((a, b) => a.releaseDate.localeCompare(b.releaseDate) || Number(b.originalLanguage === language) - Number(a.originalLanguage === language))
    .slice(0, 10)
    .map((e) => releaseToItem(e, `From ${formatShortDate(e.releaseDate)}`));
  if (inTheatres.length + newOnOtt.length + comingToOtt.length === 0) return null;
  return (
    <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
      {newOnOtt.length > 0 && (
        <PosterPanel
          id="home-streaming"
          title="New on streaming"
          tag={`${location.languageName} first`}
          hint={`Digital release dates in ${countryName}; open a title for where to watch`}
          href={`/releases?country=${country}&channel=ott`}
          items={newOnOtt}
        />
      )}
      {inTheatres.length > 0 && (
        <PosterPanel
          id="home-cinema"
          title={nearby.length > 0 ? "In cinemas" : "Recent cinema releases"}
          tag={nearby.length > 0 ? `Showing ${showing?.near ?? "near you"}` : `Last ${nowPlayingDays} days`}
          hint={
            nearby.length > 0
              ? `"Near you": showing at cinemas ${showing?.near ?? "near you"} (${showing?.provider}). Then films released in ${countryName} cinemas in the last ${nowPlayingDays} days; check the cinema for showtimes`
              : `Released in ${countryName} cinemas in the last ${nowPlayingDays} days; check the cinema for showtimes`
          }
          href={`/releases?country=${country}`}
          items={inTheatres}
        />
      )}
      {comingToOtt.length > 0 && (
        <div className="min-w-0 lg:col-span-2">
          <PosterPanel
            id="home-streaming-soon"
            title="Coming to streaming"
            tag="Dates may change"
            hint={`Announced digital release dates in ${countryName} for the next ${streamingSoonDays} days`}
            href={`/releases?country=${country}&channel=ott&when=upcoming`}
            items={comingToOtt}
          />
        </div>
      )}
    </div>
  );
}

/** Signed-in viewers: the most recent items in their Watchlist (ideas and titles). */
async function SavedForLater() {
  if (!(await getCurrentUser())) return null;
  const collections = await sessionFetch<CollectionSummary[]>("/api/collections");
  const watchlist = collections.ok ? collections.data.find((c) => c.isDefault) : undefined;
  if (!watchlist || watchlist.itemCount === 0) return null;
  const details = await sessionFetch<CollectionDetails>(`/api/collections/${watchlist.id}?pageSize=8`);
  const items = details.ok ? details.data.items.items.filter((i) => i.available) : [];
  if (items.length === 0) return null;

  return (
    <section aria-labelledby="saved-for-later" className="space-y-3">
      <div className="flex items-baseline justify-between gap-4">
        <h2 id="saved-for-later" className="text-lg font-semibold tracking-tight">
          Saved for later
        </h2>
        <Link href={`/saved/${watchlist.id}`} className="shrink-0 text-sm text-muted hover:text-accent">
          See all →
        </Link>
      </div>
      <ScrollRow label="Saved for later">
        {items.map((item) =>
          item.itemType === "experience" ? (
            <li key={`e-${item.itemId}`} className="w-64 shrink-0 snap-start sm:w-72">
              <ExperienceCard experience={{ id: item.itemId, title: item.title ?? "", summary: item.summary ?? "", occasions: [], categories: [] }} />
            </li>
          ) : (
            <li key={`t-${item.itemId}`} className="w-36 shrink-0 snap-start sm:w-40">
              <ItemCard
                sizes="160px"
                item={{
                  id: item.itemId,
                  kind: item.kind ?? "movie",
                  title: item.title ?? "",
                  originalTitle: item.title ?? "",
                  originalLanguage: item.originalLanguage ?? "",
                  releaseYear: item.releaseYear ?? null,
                  posterPath: item.posterPath ?? null,
                  voteAverage: item.voteAverage ?? 0,
                  genres: [],
                }}
              />
            </li>
          ),
        )}
      </ScrollRow>
    </section>
  );
}
