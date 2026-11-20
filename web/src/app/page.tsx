import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { ExperienceCard } from "@/components/experience-card";
import { ItemCard } from "@/components/item-card";
import { LocationPrompt } from "@/components/location-prompt";
import { OccasionCards, OccasionCardsSkeleton } from "@/components/occasion-cards";
import { PlanCard } from "@/components/plan-card";
import { ScrollRow } from "@/components/scroll-row";
import { TimeZoneSync } from "@/components/time-zone-sync";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import { recommend } from "@/lib/api/discovery";
import { getOccasions } from "@/lib/api/experiences";
import { listPlans } from "@/lib/api/plans";
import { getReleaseCalendar } from "@/lib/api/releases";
import { getCurrentUser, sessionFetch, type CollectionDetails, type CollectionSummary } from "@/lib/api/session";
import { formatShortDate } from "@/lib/format";
import { getViewerTime, occasionForNow } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";
import { isoDate, nativeFirst, releaseToItem } from "@/lib/release-items";

/** "In theatres": cinema releases in the viewer's country within this many days. */
const nowPlayingDays = 42;
/** "New on OTT": digital releases in the viewer's country within this many days. */
const newOnOttDays = 60;

export default function HomePage() {
  return (
    <div className="space-y-12">
      <section aria-labelledby="occasions" className="space-y-5">
        <div className="space-y-1">
          <h1 id="occasions" className="text-balance text-3xl font-semibold tracking-tight sm:text-4xl">
            Make your free time count
          </h1>
          <p className="text-muted">What are you planning? Pick one and we&apos;ll show you ideas right away.</p>
        </div>
        <Suspense fallback={<OccasionCardsSkeleton />}>
          <Occasions />
        </Suspense>
      </section>

      <Suspense fallback={<RowSkeleton />}>
        <RightNow />
      </Suspense>

      <Suspense fallback={null}>
        <YourPlans />
      </Suspense>

      <Suspense fallback={null}>
        <SavedForLater />
      </Suspense>

      <Suspense fallback={null}>
        <LocationPromptSlot />
      </Suspense>

      <Suspense fallback={<TitleRowSkeleton rows={2} />}>
        <MovieRows />
      </Suspense>
    </div>
  );
}

/** The occasion cards. Fetched per request (cached), so builds never need the API. */
async function Occasions() {
  await connection();
  const occasions = await getOccasions();
  return occasions.length > 0 ? <OccasionCards occasions={occasions} /> : null;
}

/**
 * Ideas that fit the viewer's local day and time (weekday evening → Tonight, weekend → Weekend, late → Stay In),
 * ranked by the recommender (personalised when signed in).
 */
async function RightNow() {
  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  const { occasion, heading } = occasionForNow(time);
  const ranked = await recommend({ occasion, country: location.country, timeZone: time.browserZone, limit: 8 });
  if (!ranked || ranked.results.length === 0) return null;

  return (
    <section aria-labelledby="right-now" className="space-y-3">
      <TimeZoneSync current={time.browserZone} />
      <div className="flex items-baseline justify-between gap-4">
        <div className="min-w-0">
          <h2 id="right-now" className="text-lg font-semibold tracking-tight">
            {heading}
          </h2>
          <p className="text-xs text-muted">
            Picked for {time.label} {time.browserZone ? "your time" : `(assuming ${time.timeZone.replace(/_/g, " ")} time)`}
          </p>
        </div>
        <Link href={`/discover/${occasion}`} className="shrink-0 text-sm text-muted hover:text-accent">
          See all →
        </Link>
      </div>
      <ScrollRow label={heading}>
        {ranked.results.map((r) => (
          <li key={r.experience.id} className="w-64 shrink-0 snap-start sm:w-72">
            <ExperienceCard experience={r.experience} occasion={occasion} reasons={r.matchReasons} saved={r.isSaved} />
          </li>
        ))}
      </ScrollRow>
    </section>
  );
}

/** Signed-in viewers: upcoming plans first, then drafts to continue (plan v3's "Upcoming" / "Continue planning"). */
async function YourPlans() {
  const [upcoming, drafts] = await Promise.all([listPlans("upcoming"), listPlans("drafts")]);
  const plans = [...upcoming, ...drafts].slice(0, 3);
  if (plans.length === 0) return null;

  return (
    <section aria-labelledby="your-plans" className="space-y-3">
      <div className="flex items-baseline justify-between gap-4">
        <h2 id="your-plans" className="text-lg font-semibold tracking-tight">
          {upcoming.length > 0 ? "Your upcoming plans" : "Continue planning"}
        </h2>
        <Link href="/plans" className="shrink-0 text-sm text-muted hover:text-accent">
          All plans →
        </Link>
      </div>
      <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {plans.map((p) => (
          <li key={p.id}>
            <PlanCard plan={p} />
          </li>
        ))}
      </ul>
    </section>
  );
}

/** Signed-in viewers: the most recent items in their Watchlist (ideas and titles). */
async function SavedForLater() {
  if (!(await getCurrentUser())) return null;
  const collections = await sessionFetch<CollectionSummary[]>("/api/collections");
  const watchlist = collections.ok ? collections.data.find((c) => c.isDefault) : undefined;
  if (!watchlist || watchlist.itemCount === 0) return null;
  const details = await sessionFetch<CollectionDetails>(`/api/collections/${watchlist.id}?pageSize=12`);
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

/** While the location is only a guess, offer to detect it. */
async function LocationPromptSlot() {
  const { markets, ...location } = await getViewerLocation();
  if (location.source === "gps" || location.source === "manual") return null;
  return <LocationPrompt location={location} markets={markets} />;
}

/**
 * One short movie hook each for cinemas and OTT, from real per-country release dates (the full set lives on /movies).
 * "New on OTT" is digital release dates, not a per-service ranking: no licensed availability feed yet.
 */
async function MovieRows() {
  await connection();
  const location = await getViewerLocation();
  const { country, countryName, language } = location;
  const today = isoDate();
  const [theatres, ott] = await Promise.all([
    getReleaseCalendar({ country, channel: "theatrical", from: isoDate(-nowPlayingDays), to: today, order: "desc", pageSize: 60 }),
    getReleaseCalendar({ country, channel: "ott", from: isoDate(-newOnOttDays), to: today, order: "desc", pageSize: 60 }),
  ]);
  const inTheatres = nativeFirst(language, theatres.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, 8);
  const newOnOtt = nativeFirst(language, ott.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, 16);

  return (
    <div className="space-y-10">
      {newOnOtt.length > 0 && (
        <TitleRow
          title={`New on OTT in ${countryName}`}
          subtitle={`Digital release dates in ${countryName}, ${location.languageName} first · open a title for where to watch`}
          href={`/releases?country=${country}&channel=ott`}
          items={newOnOtt}
        />
      )}
      {inTheatres.length > 0 && (
        <TitleRow
          title={`In theatres in ${countryName}`}
          subtitle="Recent cinema releases · more on Movies & shows"
          href="/movies"
          items={inTheatres}
        />
      )}
    </div>
  );
}

function RowSkeleton() {
  return (
    <div className="space-y-3" aria-label="Loading ideas">
      <div className="h-6 w-48 animate-pulse rounded bg-surface-2" />
      <div className="flex gap-4 overflow-hidden">
        {Array.from({ length: 4 }, (_, i) => (
          <div key={i} className="h-52 w-64 shrink-0 animate-pulse rounded-xl bg-surface sm:w-72" />
        ))}
      </div>
    </div>
  );
}
