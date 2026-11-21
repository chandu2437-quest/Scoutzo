import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { ExperienceCard } from "@/components/experience-card";
import { HomeHero } from "@/components/home-hero";
import { HomePlaces } from "@/components/home-places";
import { ItemCard } from "@/components/item-card";
import { OccasionChips } from "@/components/occasion-chips";
import { QuickActions } from "@/components/quick-actions";
import { ScrollRow } from "@/components/scroll-row";
import { TimeZoneSync } from "@/components/time-zone-sync";
import { TitleRowSkeleton } from "@/components/title-row";
import { WatchTabs } from "@/components/watch-tabs";
import { getOccasions, listExperiences } from "@/lib/api/experiences";
import { listPlans } from "@/lib/api/plans";
import { withPreferredLanguages } from "@/lib/api/preferences";
import { getReleaseCalendar } from "@/lib/api/releases";
import { getCurrentUser, sessionFetch, type CollectionDetails, type CollectionSummary } from "@/lib/api/session";
import { formatShortDate } from "@/lib/format";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";
import { formatDateRange, formatTime } from "@/lib/plan-format";
import { isoDate, nativeFirst, releaseToItem } from "@/lib/release-items";

/** "In theatres": cinema releases in the viewer's country within this many days. */
const nowPlayingDays = 42;
/** "New on OTT": digital releases in the viewer's country within this many days. */
const newOnOttDays = 60;

/**
 * Home answers "what should I do now?": one ready-made plan for now (highlighted), your next plan, four shortcuts, the
 * occasions as chips, food and things to do nearby, and one tabbed movie row. Everything else lives on its own page.
 */
export default function HomePage() {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <Suspense fallback={<div className="h-48 animate-pulse rounded-2xl bg-surface" />}>
        <Hero />
      </Suspense>
      <Suspense fallback={null}>
        <NextPlan />
      </Suspense>
      <QuickActions />
      <Suspense fallback={<div className="h-9 animate-pulse rounded-full bg-surface" />}>
        <Occasions />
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

/** A two-stop idea for the hour of day; the hero plans it with real places nearby. */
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

/** The greeting and "right now" plan. Also keeps the browser's time zone cookie in sync. */
async function Hero() {
  const location = await getViewerLocation();
  const [time, user, ideas] = await Promise.all([getViewerTime(location.country), getCurrentUser(), listExperiences({ pageSize: 100 })]);
  const slug = ideaForHour(time.hour);
  const idea = ideas.items.find((e) => e.slug === slug);
  const name = user?.firstName ?? user?.displayName;
  return (
    <>
      <TimeZoneSync current={time.browserZone} />
      <HomeHero
        greeting={`${greetingFor(time.hour)}${name ? `, ${name}` : ""}`}
        subline={`${time.label} · ${location.city ?? location.countryName}${time.browserZone ? "" : ` (assuming ${time.timeZone.replace(/_/g, " ")} time)`}`}
        idea={idea ? { id: idea.id, title: idea.title, summary: idea.summary, occasion: idea.occasions[0] ?? "tonight" } : null}
        country={location.country}
        city={location.city ?? null}
      />
    </>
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

/** The occasions, as one compact row of chips. Fetched per request (cached), so builds never need the API. */
async function Occasions() {
  await connection();
  const occasions = await getOccasions();
  return occasions.length > 0 ? <OccasionChips occasions={occasions} /> : null;
}

/** Food and things to do nearby; each panel fetches its places only when scrolled into view. */
async function NearbyNow() {
  const location = await getViewerLocation();
  return <HomePlaces country={location.country} />;
}

/** One tabbed movie row: in theatres and new on OTT, from real per-country release dates (more on /movies). */
async function Watch() {
  await connection();
  const location = await withPreferredLanguages(await getViewerLocation());
  const { country, countryName, language } = location;
  const today = isoDate();
  const [theatres, ott] = await Promise.all([
    getReleaseCalendar({ country, channel: "theatrical", from: isoDate(-nowPlayingDays), to: today, order: "desc", pageSize: 40 }),
    getReleaseCalendar({ country, channel: "ott", from: isoDate(-newOnOttDays), to: today, order: "desc", pageSize: 40 }),
  ]);
  const inTheatres = nativeFirst(language, theatres.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, 12);
  const newOnOtt = nativeFirst(language, ott.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, 12);
  return (
    <WatchTabs
      tabs={[
        { key: "theatres", label: "In theatres", hint: `Recent cinema releases in ${countryName}, ${location.languageName} first`, href: "/movies", items: inTheatres },
        { key: "ott", label: "New on OTT", hint: `Digital releases in ${countryName} · open a title for where to watch`, href: `/releases?country=${country}&channel=ott`, items: newOnOtt },
      ]}
    />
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
