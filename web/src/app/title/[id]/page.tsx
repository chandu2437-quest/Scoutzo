import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import Image from "next/image";
import { Backdrop, isTmdbPath, Poster, tmdbSrc } from "@/components/poster";
import { AddToPlanSlot } from "@/components/add-to-plan-slot";
import { CinemasNearby } from "@/components/cinemas-nearby";
import { ShowtimesPanel } from "@/components/showtimes-panel";
import { getNowShowing, liveDataProvider } from "@/lib/api/discovery";
import { listPlans } from "@/lib/api/plans";
import { getPlannableIdeas } from "@/lib/api/experiences";
import { planLink } from "@/lib/plan-link";
import { SaveButton } from "@/components/save-button";
import { OccasionIcon } from "@/components/occasion-icon";
import { InfoDialog } from "@/components/info-dialog";
import { ShareButton } from "@/components/share-button";
import { ScrollRow } from "@/components/scroll-row";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import {
  getCurrentUser,
  sessionFetch,
  type CollectionMembership,
} from "@/lib/api/session";
import { WhereToWatch } from "@/components/where-to-watch";
import { getItemAvailability } from "@/lib/api/availability";
import {
  getCatalogItem,
  getVocabularies,
  searchCatalogItems,
  type CatalogItemDetails,
  type CatalogItemTerm,
  type Vocabulary,
} from "@/lib/api/catalog";
import { resolveMarket } from "@/lib/api/reference";
import { getItemReleases } from "@/lib/api/releases";
import { getViewerLocation } from "@/lib/location";
import {
  formatDate,
  formatRating,
  formatRuntime,
  titleCase,
} from "@/lib/format";
import { languageName } from "@/lib/languages";
import { isoDate } from "@/lib/release-items";
import { ExternalIcon } from "@/components/icons";

export async function generateMetadata(
  props: PageProps<"/title/[id]">,
): Promise<Metadata> {
  const { id } = await props.params;
  const item = await getCatalogItem(id);
  return item
    ? { title: item.title, description: item.overview ?? undefined }
    : { title: "Not found" };
}

export default function TitlePage(props: PageProps<"/title/[id]">) {
  return (
    <Suspense fallback={<TitleSkeleton />}>
      <TitleContent params={props.params} searchParams={props.searchParams} />
    </Suspense>
  );
}

async function TitleContent({
  params,
  searchParams,
}: Pick<PageProps<"/title/[id]">, "params" | "searchParams">) {
  const { id } = await params;
  const [item, vocabularies] = await Promise.all([
    getCatalogItem(id),
    getVocabularies(),
  ]);
  if (!item) notFound();

  const runtime = formatRuntime(item.runtimeMinutes);
  const releaseDate = formatDate(item.releaseDate);
  // "Expected" vs "Released" depends on today's date: request time only.
  await connection();
  const upcoming = isFuture(item.releaseDate);
  const { country: viewerCountry } = await getViewerLocation();
  const attributes = (item.attributes ?? {}) as Record<string, unknown>;
  // Dinner + movie with this film: straight into planning (real showtimes where available, else an idea).
  const plannable = item.kind === "movie" ? await getPlannableIdeas(viewerCountry) : [];
  const dinnerAndMovie = plannable.find((p) => p.template.slug === "dinner-and-a-movie");
  // A night in with this film: the planner checks where it's streaming in the viewer's country (or says it isn't).
  const nightIn = plannable.find((p) => p.template.slug === "at-home-movie-night");
  const cast = Array.isArray(attributes.cast)
    ? (attributes.cast as CastMember[])
    : [];
  const crew = Array.isArray(attributes.crew)
    ? (attributes.crew as CrewMember[])
    : [];
  const ratings = (attributes.ratings ?? {}) as Record<string, string>;
  const ageRating =
    ratings[viewerCountry] && ratings[viewerCountry] !== "NR"
      ? ratings[viewerCountry]
      : null;

  return (
    <article className="flex flex-col gap-4 sm:gap-6">
      <Backdrop path={item.backdropPath} />
      <div className="grid gap-8 md:grid-cols-[260px_1fr]">
        <div className="space-y-4">
          <div className="mx-auto w-48 md:w-full">
            <Poster
              id={item.id}
              title={item.title}
              path={item.posterPath}
              sizes="(min-width: 768px) 260px, 192px"
              priority
            />
          </div>
          {/* Wider screens: the timeline sits under the poster. Phones get it after Where to watch (below). */}
          <Suspense fallback={null}>
            <TimelineSection
              item={item}
              searchParams={searchParams}
              className="hidden md:block"
            />
          </Suspense>
        </div>

        <div className="space-y-5">
          <header className="space-y-2">
            <p className="text-xs font-medium uppercase tracking-wider text-accent">
              {item.kind}
            </p>
            <h1 className="text-balance text-3xl font-semibold tracking-tight sm:text-4xl">
              {item.title}
            </h1>
            {item.originalTitle !== item.title && (
              <p className="text-muted" lang={item.originalLanguage}>
                {item.originalTitle}
              </p>
            )}
            <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-muted">
              {item.releaseYear && <span>{item.releaseYear}</span>}
              <Dot />
              <span>{languageName(item.originalLanguage)}</span>
              {runtime && (
                <>
                  <Dot />
                  <span>{runtime}</span>
                </>
              )}
              <Dot />
              {item.voteCount > 0 ? (
                <span
                  className="inline-flex items-center gap-1 text-fg"
                  title="TMDB user rating"
                >
                  <span aria-hidden className="text-accent">
                    ★
                  </span>
                  <span className="font-semibold">
                    {formatRating(item.voteAverage)}
                  </span>
                  <span className="text-muted">
                    ({item.voteCount.toLocaleString("en-US")} TMDB votes)
                  </span>
                </span>
              ) : (
                <span>Not yet rated</span>
              )}
              {/* The age rating for the viewer's country, when the source has one (e.g. "UA", "PG-13"). */}
              {ageRating && (
                <span
                  className="rounded border border-border px-1.5 py-0.5 text-xs font-semibold text-fg"
                  title={`Age rating in ${viewerCountry}`}
                >
                  {ageRating}
                </span>
              )}
              <InfoDialog label="All details" title="Details">
                <Facts
                  item={item}
                  releaseDate={releaseDate}
                  upcoming={upcoming}
                />
              </InfoDialog>
            </div>
          </header>

          <Suspense
            fallback={
              <div className="h-10 w-32 animate-pulse rounded-lg bg-surface" />
            }
          >
            <div className="flex flex-wrap items-start gap-2">
              <StatusAction item={item} searchParams={searchParams} />
              <SaveSection titleId={item.id} />
              <ShareButton title={item.title} />
              <AddToPlanSlot
                item={{ type: "title", id: item.id }}
                occasion="movie-night"
                returnTo={`/title/${item.id}`}
              />
            </div>
          </Suspense>

          {item.genres.length > 0 && (
            <ul className="flex flex-wrap gap-2">
              {item.genres.map((g) => (
                <li key={g}>
                  <Link
                    href={`/browse?genre=${g}`}
                    className="rounded-full border border-border px-3 py-1 text-xs hover:border-accent"
                  >
                    {item.terms.find(
                      (t) => t.vocabulary === "genre" && t.code === g,
                    )?.displayName ?? titleCase(g)}
                  </Link>
                </li>
              ))}
            </ul>
          )}

          {item.overview && (
            <p className="max-w-3xl leading-relaxed">{item.overview}</p>
          )}

          {/* Key crew, as TMDB reports it (e.g. "S. S. Rajamouli · Director, Screenplay"). */}
          {crew.length > 0 && (
            <ul className="grid grid-cols-2 gap-x-6 gap-y-2 text-sm sm:grid-cols-3">
              {crew.slice(0, 6).map((c) => (
                <li key={c.id} className="min-w-0">
                  <p className="truncate font-semibold">{c.name}</p>
                  <p className="truncate text-xs text-muted">{c.job}</p>
                </li>
              ))}
            </ul>
          )}

          {/* Its own boundary: switching country re-renders only this section. */}
          <Suspense
            fallback={
              <div
                className="h-48 animate-pulse rounded-xl bg-surface"
                aria-label="Loading where to watch"
              />
            }
          >
            <WhereToWatchSection itemId={item.id} searchParams={searchParams} />
          </Suspense>
          <Suspense fallback={null}>
            <TimelineSection
              item={item}
              searchParams={searchParams}
              className="md:hidden"
            />
          </Suspense>
          {/* Movies in cinemas now: real cinemas nearby (no showtimes feed yet; the panel says so). */}
          <Suspense fallback={null}>
            <CinemasSection item={item} searchParams={searchParams} />
          </Suspense>
        </div>
      </div>

      {cast.length > 0 && <TopCast cast={cast} />}

      {/* Make a plan around it (spec figure): the occasions a title fits. */}
      <section aria-labelledby="plan-it" className="space-y-2">
        <h2 id="plan-it" className="text-lg font-semibold tracking-tight">
          Make a plan around it
        </h2>
        <ul className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          {[
            {
              href: "/discover/movie-night",
              title: "Make a movie night",
              hint: "Ideas for watching it together",
              icon: "movie-night",
            },
            {
              href: dinnerAndMovie
                ? planLink(dinnerAndMovie.ideaId, { title: item.id, from: "movie-night" })
                : "/discover/movie-night?setting=out",
              title: "Dinner + movie",
              hint: dinnerAndMovie ? "Dinner near a cinema, timed to this film" : "Dinner near a cinema, then the film",
              icon: "date-night",
            },
            {
              href: nightIn ? planLink(nightIn.ideaId, { title: item.id, from: "stay-in" }) : "/discover/stay-in?into=movies",
              title: nightIn ? "Watch it at home" : "Stay in",
              hint: nightIn ? "A night in with this film, where it's streaming" : "Snacks and a cosy night at home",
              icon: "stay-in",
            },
          ].map((l) => (
            <li key={l.title}>
              <Link
                href={l.href}
                className="group flex items-center gap-3 rounded-xl border border-border bg-surface p-3 transition hover:border-accent"
              >
                <span className="grid size-10 shrink-0 place-items-center rounded-full bg-accent/10 text-accent">
                  <OccasionIcon code={l.icon} className="size-5" />
                </span>
                <span className="min-w-0">
                  <span className="block text-sm font-semibold group-hover:text-accent">
                    {l.title} →
                  </span>
                  <span className="block truncate text-xs text-muted">
                    {l.hint}
                  </span>
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>

      <Suspense fallback={<TitleRowSkeleton rows={1} />}>
        <SimilarTitles item={item} />
      </Suspense>

      <Tags terms={item.terms} vocabularies={vocabularies} />
    </article>
  );
}

async function WhereToWatchSection({
  itemId,
  searchParams,
}: { itemId: string } & Pick<PageProps<"/title/[id]">, "searchParams">) {
  const { country } = await searchParams;
  // Default to the viewer's own country (saved location or browser guess) rather than the first market.
  const { markets, country: viewerCountry } = await getViewerLocation();
  const market = resolveMarket(markets, country ?? viewerCountry);
  if (!market) return null;

  const availability = await getItemAvailability(itemId, market.country);
  if (!availability) {
    // No availability source covers this title yet. Say so rather than guess.
    return (
      <section
        aria-labelledby="where-to-watch"
        className="rounded-xl border border-border bg-surface p-5"
      >
        <h2 id="where-to-watch" className="font-semibold">
          Where to watch
        </h2>
        <p className="mt-2 text-sm text-muted">
          Streaming availability for this title isn&apos;t connected yet. We
          only show providers from a verified data feed.
        </p>
      </section>
    );
  }

  return (
    <WhereToWatch
      availability={availability}
      market={market}
      markets={markets}
      hrefFor={(c) => `/title/${itemId}?country=${c}`}
    />
  );
}

type Step = {
  date: string | null;
  label: string;
  detail: string;
  tone: "cinema" | "digital" | "stream";
};

/**
 * The title's journey in one country, from data we hold: cinema and digital release dates (Releases module, TMDB) and the
 * streaming services it is on (Availability, powered by JustWatch). A service gets a date only when we saw it arrive;
 * services already there when we started tracking show as "now" without a date. Nothing is guessed.
 */
async function TimelineSection({
  item,
  searchParams,
  className = "",
}: { item: CatalogItemDetails; className?: string } & Pick<
  PageProps<"/title/[id]">,
  "searchParams"
>) {
  const { country } = await searchParams;
  const { markets, country: viewerCountry } = await getViewerLocation();
  const market = resolveMarket(markets, country ?? viewerCountry);
  if (!market) return null;

  const [releases, availability] = await Promise.all([
    item.kind === "movie"
      ? getItemReleases(item.id, market.country)
      : Promise.resolve(null),
    getItemAvailability(item.id, market.country),
  ]);
  const steps: Step[] = [
    ...(releases?.releases ?? []).map((r) => ({
      date: r.releaseDate.slice(0, 10),
      label: r.channel === "theatrical" ? "In cinemas" : "Digital release",
      detail: [r.note, r.confidence === "tentative" ? "date may change" : null]
        .filter(Boolean)
        .join(" · "),
      tone:
        r.channel === "theatrical" ? ("cinema" as const) : ("digital" as const),
    })),
    // One step per streaming service (subscription, free or with ads); rent/buy stores are in Where to watch.
    ...[
      ...new Map(
        (availability?.offers ?? [])
          .filter((o) => o.accessType !== "rent" && o.accessType !== "buy")
          .map((o) => [o.providerId, o]),
      ).values(),
    ].map((o) => ({
      date: o.availableFrom ?? null,
      label: `On ${o.providerName}`,
      detail: o.availableFrom ? "first seen" : `streaming now`,
      tone: "stream" as const,
    })),
  ].sort((a, b) => (a.date ?? "9999").localeCompare(b.date ?? "9999"));
  if (steps.length === 0) return null;
  const today = isoDate();

  return (
    <section
      aria-label={`Release and streaming timeline in ${market.name}`}
      className={`rounded-xl border border-border bg-surface p-4 ${className}`}
    >
      <h2 className="text-sm font-semibold">
        Release &amp; streaming timeline
        <span className="block text-xs font-normal text-muted">
          in {market.name}
        </span>
      </h2>
      <ol className="mt-3 space-y-0">
        {steps.map((s, i) => {
          const future = s.date !== null && s.date > today;
          return (
            <li
              key={`${s.label}-${s.date}`}
              className="relative flex gap-2.5 pb-3 last:pb-0"
            >
              {i < steps.length - 1 && (
                <span
                  aria-hidden
                  className="absolute top-4 left-[7px] h-full border-l-2 border-border"
                />
              )}
              <span
                aria-hidden
                className={`relative mt-1 size-4 shrink-0 rounded-full border-2 ${future ? "border-accent bg-bg" : s.tone === "stream" ? "border-emerald-500 bg-emerald-500" : "border-accent bg-accent"}`}
              />
              <div className="min-w-0">
                <p className="text-sm font-medium">
                  {s.label}
                  {future && (
                    <span className="ml-2 rounded bg-accent/10 px-1.5 py-0.5 text-[11px] font-semibold text-accent">
                      Upcoming
                    </span>
                  )}
                </p>
                <p className="text-xs text-muted">
                  {s.date ? formatDate(s.date) : "Now"}
                  {s.detail && ` · ${s.detail}`}
                </p>
              </div>
            </li>
          );
        })}
      </ol>
      <p className="mt-3 text-xs text-muted">
        Release dates: TMDB. Streaming: JustWatch via TMDB. Dates are labelled
        by what we know.
      </p>
    </section>
  );
}

/** The visitor's collections for this title (personal: fetched per request, never cached). */
async function SaveSection({ titleId }: { titleId: string }) {
  const user = await getCurrentUser();
  const item = { type: "title", id: titleId } as const;
  if (!user)
    return (
      <SaveButton item={item} returnTo={`/title/${titleId}`} initial={null} />
    );
  const result = await sessionFetch<CollectionMembership[]>(
    `/api/collections/membership?itemType=title&itemId=${titleId}`,
  );
  return (
    <SaveButton
      item={item}
      returnTo={`/title/${titleId}`}
      initial={result.ok ? result.data : null}
    />
  );
}

/** True when an ISO date (yyyy-mm-dd) is after today (UTC). */
function isFuture(date: string | null | undefined): boolean {
  return !!date && date.slice(0, 10) > isoDate();
}

/** Recent cinema releases count as "maybe still showing" for this many days. */
const cinemaWindowDays = 42;

/**
 * The action that fits the title's status in the viewer's country: a showtimes search for a recent cinema release (we have
 * no showtimes feed, so it opens a web search rather than implying live listings), "Expected …" for an upcoming release,
 * otherwise a jump to Where to watch. Release dates come from the Releases module (TMDB).
 */
/**
 * The title's release status in the viewer's market: in cinemas now (a theatrical release in the last six weeks), or the next
 * upcoming release. Shared by the status action and Cinemas near you; Releases data is cached, so asking twice is free.
 */
async function cinemaStatus(
  item: CatalogItemDetails,
  searchParams: PageProps<"/title/[id]">["searchParams"],
) {
  const { country } = await searchParams;
  const location = await getViewerLocation();
  const market = resolveMarket(location.markets, country ?? location.country);
  await connection();
  const today = isoDate();
  const releases =
    market && item.kind === "movie"
      ? ((await getItemReleases(item.id, market.country))?.releases ?? [])
      : [];
  const since = isoDate(-cinemaWindowDays);
  const inCinemas = releases.some(
    (r) =>
      r.channel === "theatrical" &&
      r.releaseDate.slice(0, 10) <= today &&
      r.releaseDate.slice(0, 10) >= since,
  );
  const next = releases
    .filter((r) => r.releaseDate.slice(0, 10) > today)
    .sort((a, b) => a.releaseDate.localeCompare(b.releaseDate))[0];
  const upcoming =
    next && !releases.some((r) => r.releaseDate.slice(0, 10) <= today)
      ? next
      : null;
  const where = location.city ?? market?.name ?? "";
  const showtimesSearch = `https://www.google.com/search?q=${encodeURIComponent(`${item.title} showtimes ${where}`.trim())}`;
  return { inCinemas, upcoming, showtimesSearch, country: location.country, city: location.city, today, since, markets: location.markets };
}

/**
 * In cinemas in any of our markets (a theatrical release in the last six weeks). Indian films often open in US cinemas the
 * same day without a US date in TMDB, so a showtimes provider is asked whenever the movie is out somewhere; it then says
 * whether any cinema near the viewer actually shows it.
 */
async function inCinemasAnywhere(
  item: CatalogItemDetails,
  markets: { country: string }[],
  today: string,
  since: string,
): Promise<boolean> {
  if (item.kind !== "movie") return false;
  const all = await Promise.all(
    markets.map((m) => getItemReleases(item.id, m.country)),
  );
  return all.some((r) =>
    (r?.releases ?? []).some(
      (x) =>
        x.channel === "theatrical" &&
        x.releaseDate.slice(0, 10) <= today &&
        x.releaseDate.slice(0, 10) >= since,
    ),
  );
}

async function StatusAction({
  item,
  searchParams,
}: { item: CatalogItemDetails } & Pick<
  PageProps<"/title/[id]">,
  "searchParams"
>) {
  const { inCinemas, upcoming, showtimesSearch } = await cinemaStatus(
    item,
    searchParams,
  );

  const primary =
    "inline-flex h-8 items-center gap-1.5 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg hover:opacity-90";
  if (inCinemas) {
    return (
      <a
        href={showtimesSearch}
        target="_blank"
        rel="noopener noreferrer"
        title="Opens a web search: Scoutzo doesn't have live showtimes"
        className={primary}
      >
        Find showtimes <ExternalIcon />
      </a>
    );
  }
  if (upcoming) {
    return (
      <span className="inline-flex h-8 items-center rounded-lg border border-accent/40 bg-accent/10 px-3 text-[13px] font-medium text-accent">
        Expected {upcoming.channel === "ott" ? "on OTT" : "in cinemas"}{" "}
        {formatDate(upcoming.releaseDate)}
        {upcoming.confidence === "tentative" ? " (may change)" : ""}
      </span>
    );
  }
  // Otherwise nothing extra: Where to watch is right below.
  return null;
}

/**
 * Showtimes near the viewer when a licensed provider covers their country (MovieGlu) and the movie is in cinemas in any
 * of our markets; otherwise, while it's in cinemas in their own market, nearby cinemas without times. `?showtimes=1` shows the panel for any movie (to try it with the
 * provider's sandbox, whose films are older releases).
 */
async function CinemasSection({
  item,
  searchParams,
}: { item: CatalogItemDetails } & Pick<
  PageProps<"/title/[id]">,
  "searchParams"
>) {
  const [status, { showtimes }] = await Promise.all([
    cinemaStatus(item, searchParams),
    searchParams,
  ]);
  const { inCinemas, showtimesSearch, country } = status;
  if (item.kind !== "movie") return null;
  const provider = await liveDataProvider(country, "showtimes");
  const forced = showtimes === "1";
  if (!provider) {
    if (!inCinemas && !forced) return null;
    return (
      <CinemasNearby
        movieTitle={item.title}
        country={country}
        showtimesSearch={showtimesSearch}
      />
    );
  }
  if (
    !inCinemas &&
    !forced &&
    !(await inCinemasAnywhere(item, status.markets, status.today, status.since)) &&
    !(await getNowShowing(country, status.city))?.titles.some(
      (t) => t.id === item.id,
    )
  )
    return null;
  const user = await getCurrentUser();
  const plans = user
    ? (await listPlans("all")).filter(
        (p) => p.status === "draft" || p.status === "scheduled",
      )
    : null;
  return (
    <ShowtimesPanel
      titleId={item.id}
      movieTitle={item.title}
      country={country}
      plans={plans}
      showtimesSearch={showtimesSearch}
    />
  );
}

/**
 * Similar titles: the same first genre, the title's own language first, most popular first. Built from our catalog (TMDB
 * metadata); no recommendation feed is implied.
 */
async function SimilarTitles({ item }: { item: CatalogItemDetails }) {
  const genre = item.genres[0];
  if (!genre) return null;
  const [same, all] = await Promise.all([
    searchCatalogItems({
      genre,
      language: item.originalLanguage,
      sort: "popularity",
      pageSize: 12,
    }),
    searchCatalogItems({ genre, sort: "popularity", pageSize: 12 }),
  ]);
  const seen = new Set([item.id]);
  const items = [
    ...(same.ok ? same.data.items : []),
    ...(all.ok ? all.data.items : []),
  ]
    .filter((i) => !seen.has(i.id) && seen.add(i.id))
    .slice(0, 12);
  if (items.length === 0) return null;
  const genreName =
    item.terms.find((t) => t.vocabulary === "genre" && t.code === genre)
      ?.displayName ?? titleCase(genre);
  return (
    <TitleRow
      title="Similar titles"
      tag={genreName}
      hint={`Popular ${genreName.toLowerCase()} titles, ${languageName(item.originalLanguage)} first`}
      href={`/browse?genre=${genre}`}
      items={items}
    />
  );
}

function Dot() {
  return <span aria-hidden>·</span>;
}

function Tags({
  terms,
  vocabularies,
}: {
  terms: CatalogItemTerm[];
  vocabularies: Vocabulary[];
}) {
  // Genres are already shown as chips above; group the descriptive tags by vocabulary.
  const groups = vocabularies
    .filter((v) => v.code !== "genre")
    .map((v) => ({
      vocabulary: v,
      terms: terms.filter((t) => t.vocabulary === v.code),
    }))
    .filter((g) => g.terms.length > 0);
  if (groups.length === 0) return null;

  return (
    <section className="rounded-xl border border-border bg-surface p-5">
      <h2 className="font-semibold">What it&apos;s like</h2>
      {groups.length === 0 ? (
        <p className="mt-2 text-sm text-muted">No descriptive tags yet.</p>
      ) : (
        <dl className="mt-4 space-y-3">
          {groups.map(({ vocabulary, terms }) => (
            <div
              key={vocabulary.code}
              className="grid grid-cols-[96px_1fr] items-start gap-3"
            >
              <dt className="pt-1 text-xs font-medium text-muted">
                {vocabulary.displayName}
              </dt>
              <dd className="flex flex-wrap gap-2">
                {terms.map((t) => (
                  <span
                    key={`${t.code}-${t.source}`}
                    className="inline-flex items-center gap-1.5 rounded-full bg-surface-2 px-3 py-1 text-xs"
                    title={
                      t.source === "ai"
                        ? `AI-suggested · ${Math.round(t.confidence * 100)}% confidence`
                        : `Source: ${t.source}`
                    }
                  >
                    {t.displayName}
                    {t.source === "ai" && (
                      <span className="rounded bg-accent/15 px-1 text-[10px] font-semibold uppercase text-accent">
                        AI
                      </span>
                    )}
                  </span>
                ))}
              </dd>
            </div>
          ))}
        </dl>
      )}
      <p className="mt-4 text-xs text-muted">
        Tags marked AI are suggestions and may be imperfect.
      </p>
    </section>
  );
}

function externalLink(source: string, value: string): string | null {
  if (source === "imdb") return `https://www.imdb.com/title/${value}/`;
  if (source === "tmdb") {
    const [type, id] = value.split(":");
    return type && id ? `https://www.themoviedb.org/${type}/${id}` : null;
  }
  return null;
}

type CastMember = {
  id: number;
  name: string;
  character: string | null;
  profilePath: string | null;
};
type CrewMember = { id: number; name: string; job: string };

/** Top-billed cast (TMDB, billing order): photo, name and role; scrolls sideways. Not linked yet (actor pages come later). */
function TopCast({ cast }: { cast: CastMember[] }) {
  return (
    <section aria-labelledby="cast" className="space-y-2">
      <h2 id="cast" className="text-lg font-semibold tracking-tight">
        Top billed cast
      </h2>
      <ScrollRow label="Top billed cast">
        {cast.map((c) => (
          <li key={c.id} className="w-28 shrink-0 snap-start sm:w-32">
            <div>
              <span className="relative block aspect-[2/3] overflow-hidden rounded-lg bg-surface-2">
                {isTmdbPath(c.profilePath) ? (
                  <Image
                    src={tmdbSrc("profile", c.profilePath)}
                    alt=""
                    fill
                    sizes="128px"
                    className="object-cover"
                  />
                ) : (
                  <span className="grid size-full place-items-center text-2xl font-semibold text-muted">
                    {c.name.slice(0, 1)}
                  </span>
                )}
              </span>
              <span className="mt-1.5 block truncate text-sm font-semibold">
                {c.name}
              </span>
              {c.character && (
                <span className="block truncate text-xs text-muted">
                  {c.character}
                </span>
              )}
            </div>
          </li>
        ))}
      </ScrollRow>
    </section>
  );
}

const plainKeys = new Set(["cast", "crew", "ratings", "budget", "revenue"]);

function Facts({
  item,
  releaseDate,
  upcoming,
}: {
  item: CatalogItemDetails;
  releaseDate: string | null;
  upcoming: boolean;
}) {
  const attributes = (item.attributes ?? {}) as Record<string, unknown>;
  const simple = Object.entries(attributes).filter(
    ([k, v]) => !plainKeys.has(k) && v !== null && typeof v !== "object",
  );
  const money = (v: unknown) =>
    typeof v === "number" && v > 0 ? `$${v.toLocaleString("en-US")}` : null;
  const ratings = Object.entries(
    (attributes.ratings ?? {}) as Record<string, string>,
  ).filter(([c]) => c === "US" || c === "IN");
  const externalIds = Object.entries(item.externalIds);

  return (
    <div className="space-y-4 text-sm">
      <dl className="grid grid-cols-2 gap-x-6 gap-y-3">
        {releaseDate && (
          <Fact
            label={
              upcoming
                ? item.kind === "series"
                  ? "Premieres"
                  : "Expected"
                : item.kind === "series"
                  ? "First aired"
                  : "Released"
            }
            value={releaseDate}
          />
        )}
        <Fact
          label="Original language"
          value={languageName(item.originalLanguage)}
        />
        {item.runtimeMinutes ? (
          <Fact
            label="Runtime"
            value={formatRuntime(item.runtimeMinutes) ?? ""}
          />
        ) : null}
        {simple.map(([key, value]) => (
          <Fact
            key={key}
            label={titleCase(key)}
            value={
              typeof value === "string"
                ? key === "tagline"
                  ? value
                  : titleCase(value)
                : String(value)
            }
          />
        ))}
        {money(attributes.budget) && (
          <Fact label="Budget" value={money(attributes.budget)!} />
        )}
        {money(attributes.revenue) && (
          <Fact label="Box office" value={money(attributes.revenue)!} />
        )}
        {ratings.map(([country, rating]) => (
          <Fact
            key={country}
            label={`Age rating (${country})`}
            value={rating === "NR" ? "Not rated" : rating}
          />
        ))}
      </dl>
      {externalIds.length > 0 && (
        <div className="flex flex-wrap gap-2 border-t border-border pt-3">
          {externalIds.map(([source, value]) => {
            const href = externalLink(source, value);
            const label = source.toUpperCase();
            return href ? (
              <a
                key={source}
                href={href}
                target="_blank"
                rel="noreferrer"
                className="rounded-md border border-border px-2 py-1 text-xs hover:border-accent"
              >
                {label} <ExternalIcon />
              </a>
            ) : (
              <span
                key={source}
                className="rounded-md border border-border px-2 py-1 text-xs text-muted"
              >
                {label}: {value}
              </span>
            );
          })}
        </div>
      )}
      <p className="text-xs text-muted">Source: TMDB.</p>
    </div>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div className="min-w-0">
      <dt className="text-xs text-muted">{label}</dt>
      <dd className="truncate font-medium">{value}</dd>
    </div>
  );
}

function TitleSkeleton() {
  return (
    <div
      className="grid gap-8 md:grid-cols-[260px_1fr]"
      aria-busy="true"
      aria-label="Loading title"
    >
      <div className="mx-auto aspect-[2/3] w-48 animate-pulse rounded-lg bg-surface md:w-full" />
      <div className="space-y-4">
        <div className="h-4 w-16 animate-pulse rounded bg-surface" />
        <div className="h-9 w-2/3 animate-pulse rounded bg-surface" />
        <div className="h-4 w-1/2 animate-pulse rounded bg-surface" />
        <div className="h-24 w-full animate-pulse rounded bg-surface" />
      </div>
    </div>
  );
}
