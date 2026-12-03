import type { Metadata } from "next";
import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { HeroCarousel, type HeroSlide } from "@/components/hero-carousel";
import { isTmdbPath } from "@/components/poster";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import {
  getCatalogItem,
  getVocabularyTerms,
  searchCatalogItems,
  type CatalogItemFilters,
  type CatalogItemSummary,
} from "@/lib/api/catalog";
import { getReleaseCalendar } from "@/lib/api/releases";
import { formatRating, formatShortDate } from "@/lib/format";
import { languageName } from "@/lib/languages";
import {
  withPreferredGenres,
  withPreferredLanguages,
} from "@/lib/api/preferences";
import { getViewerLocation, type ViewerLocation } from "@/lib/location";
import { combineInCinemas, isoDate, nativeFirst, releaseToItem, showingToItem } from "@/lib/release-items";
import { getNowShowing } from "@/lib/api/discovery";
import { browseHref } from "../browse/filters";

/** Genres shown as rows, in this order (only those with titles appear). */
const homeGenres = [
  "action",
  "thriller",
  "drama",
  "comedy",
  "romance",
  "crime",
  "family",
  "science-fiction",
  "mystery",
  "horror",
];

/** Hero slides: the most popular movies released in this many days. */
const featuredWindowDays = 90;
const featuredCount = 5;

/** "Recent" rows and their "See all" pages cover titles released in this many days, up to today. */
const recentWindowDays = 90;

/** "Now in theatres": theatrical releases in the viewer's country within this many days. */
const nowPlayingDays = 42;
const comingSoonDays = 60;

/** Items per row. */
const rowSize = 12;

export const metadata: Metadata = {
  title: "Movies & shows",
  description:
    "What's in theatres in your country, what's coming, and popular movies and series in your language.",
};

/** The tabs (spec figure): For you, Movies, TV, Theatres, Streaming. */
const tabs = [
  { code: "for-you", name: "For you" },
  { code: "movies", name: "Movies" },
  { code: "tv", name: "TV" },
  { code: "theatres", name: "Theatres" },
  { code: "streaming", name: "Streaming" },
] as const;
type Tab = (typeof tabs)[number]["code"];

export default function MoviesPage(props: PageProps<"/movies">) {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <header className="flex items-center justify-between gap-4">
        <h1 className="text-gradient w-fit text-2xl font-bold tracking-tight sm:text-3xl">
          Movies &amp; shows
        </h1>
        <Link
          href="/discover/movie-night"
          className="shrink-0 text-sm text-muted hover:text-accent"
        >
          Plan a movie night →
        </Link>
      </header>
      {/* The tab is request-time data: read inside Suspense so the page keeps a static shell. */}
      <Suspense fallback={<TitleRowSkeleton rows={3} />}>
        <MoviesTab searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

async function MoviesTab({
  searchParams,
}: Pick<PageProps<"/movies">, "searchParams">) {
  const { tab: raw } = await searchParams;
  const tab: Tab = tabs.find((t) => t.code === raw)?.code ?? "for-you";
  return (
    <>
      <nav
        aria-label="Movies and shows"
        className="-mx-4 flex items-center gap-1 overflow-x-auto border-b border-border px-4 [scrollbar-width:none] sm:-mx-6 sm:px-6"
      >
        {tabs.map((t) => (
          <Link
            key={t.code}
            href={t.code === "for-you" ? "/movies" : `/movies?tab=${t.code}`}
            aria-current={t.code === tab ? "page" : undefined}
            className={`-mb-px inline-flex h-11 shrink-0 items-center border-b-2 px-3 text-sm whitespace-nowrap transition ${
              t.code === tab
                ? "border-accent font-semibold text-fg"
                : "border-transparent text-muted hover:text-fg"
            }`}
          >
            {t.name}
          </Link>
        ))}
      </nav>

      {tab === "for-you" && (
        <>
          <Suspense
            fallback={
              <div
                className="h-64 animate-pulse rounded-2xl bg-surface sm:h-80"
                aria-label="Loading featured titles"
              />
            }
          >
            <FeaturedTitle />
          </Suspense>
          <Row kind="popular" />
          <Row kind="streaming" />
          <Row kind="cinema" />
          <Row kind="coming" />
          <Row kind="streaming-soon" />
          <Suspense
            fallback={
              <div className="h-9 animate-pulse rounded-full bg-surface" />
            }
          >
            <Shortcuts />
          </Suspense>
        </>
      )}
      {tab === "movies" && (
        <>
          <Row kind="popular-movies" />
          <Row kind="new-movies" />
          <Row kind="cinema" />
          <Row kind="coming" />
        </>
      )}
      {tab === "tv" && (
        <>
          <Row kind="popular-series" />
          <Row kind="new-series" />
        </>
      )}
      {tab === "theatres" && (
        <>
          <Row kind="cinema" />
          <Row kind="coming" />
          <Link
            href="/releases"
            className="text-sm font-medium text-accent hover:underline"
          >
            Full release calendar →
          </Link>
        </>
      )}
      {tab === "streaming" && (
        <>
          <Row kind="streaming" />
          <Row kind="streaming-soon" />
        </>
      )}
    </>
  );
}

type RowKind =
  | "popular"
  | "streaming"
  | "streaming-soon"
  | "cinema"
  | "coming"
  | "native-new"
  | "popular-movies"
  | "new-movies"
  | "popular-series"
  | "new-series";

function Row({ kind }: { kind: RowKind }) {
  return (
    <Suspense fallback={<TitleRowSkeleton rows={1} />}>
      <RowContent kind={kind} />
    </Suspense>
  );
}

/** One row of real titles: catalog popularity, or per-country release dates (cinema or digital) from the Releases module. */
async function RowContent({ kind }: { kind: RowKind }) {
  await connection();
  const location = await withPreferredLanguages(await getViewerLocation());
  const { country, countryName, language, languageName: lang } = location;
  const today = isoDate();
  const recent = {
    releasedFrom: isoDate(-recentWindowDays),
    releasedTo: today,
    sort: "newest" as const,
  };
  const releases = async (
    channel: "theatrical" | "ott",
    from: string,
    to: string,
    order: "asc" | "desc",
    label: (d: string) => string,
  ) =>
    nativeFirst(
      language,
      (
        await getReleaseCalendar({
          country,
          channel,
          from,
          to,
          order,
          pageSize: 60,
        })
      ).items.map((e) => releaseToItem(e, label(e.releaseDate))),
    ).slice(0, rowSize);

  switch (kind) {
    case "popular": {
      const items = await searchNativeFirst(location, {
        releasedTo: today,
        sort: "popularity",
      });
      return items.length > 0 ? (
        <TitleRow
          title="Popular now"
          tag={`${lang} first`}
          hint="Most popular on TMDB right now"
          href={browseHref({ releasedTo: today })}
          items={items}
        />
      ) : null;
    }
    case "streaming": {
      const items = await releases(
        "ott",
        isoDate(-60),
        today,
        "desc",
        formatShortDate,
      );
      return items.length > 0 ? (
        <TitleRow
          title="New on streaming"
          tag="Last 60 days"
          hint={`Digital release dates in ${countryName}; open a title for where to watch`}
          href={`/releases?country=${country}&channel=ott`}
          items={items}
        />
      ) : null;
    }
    case "streaming-soon": {
      const items = await releases(
        "ott",
        isoDate(1),
        isoDate(comingSoonDays),
        "asc",
        (d) => `From ${formatShortDate(d)}`,
      );
      return items.length > 0 ? (
        <TitleRow
          title="Coming to streaming"
          tag="Dates may change"
          href={`/releases?country=${country}&channel=ott&when=upcoming`}
          items={items}
        />
      ) : null;
    }
    case "cinema": {
      // Combined by availability: showing near the viewer (showtimes provider) first, then TMDB's recent release dates.
      const [released, showing] = await Promise.all([
        releases("theatrical", isoDate(-nowPlayingDays), today, "desc", formatShortDate),
        getNowShowing(country, location.city),
      ]);
      const nearby = (showing?.titles ?? []).map((t) => showingToItem(t, "Near you"));
      const items = combineInCinemas(language, nearby, released).slice(0, rowSize);
      return items.length > 0 ? (
        <TitleRow
          title={nearby.length > 0 ? "In cinemas" : "Recent cinema releases"}
          tag={nearby.length > 0 ? `Showing ${showing?.near ?? "near you"}` : `${lang} first`}
          hint={
            nearby.length > 0
              ? `"Near you": showing at cinemas ${showing?.near ?? "near you"} (${showing?.provider}). Then films released in ${countryName} cinemas in the last ${nowPlayingDays} days; check the cinema for showtimes`
              : `Released in ${countryName} cinemas in the last ${nowPlayingDays} days; check the cinema for showtimes`
          }
          href={`/releases?country=${country}&when=now`}
          items={items}
        />
      ) : null;
    }
    case "coming": {
      const items = await releases(
        "theatrical",
        isoDate(1),
        isoDate(comingSoonDays),
        "asc",
        (d) => `Opens ${formatShortDate(d)}`,
      );
      return items.length > 0 ? (
        <TitleRow
          title="Coming soon to cinemas"
          tag="Dates may change"
          href={`/releases?country=${country}&when=upcoming`}
          items={items}
        />
      ) : null;
    }
    case "native-new": {
      const items = itemsOf(
        await searchCatalogItems({ language, ...recent, pageSize: rowSize }),
      );
      return items.length > 0 ? (
        <TitleRow
          title={`New in ${lang}`}
          href={browseHref({ language, ...recent })}
          items={items}
        />
      ) : null;
    }
    case "popular-movies":
    case "popular-series": {
      const k = kind === "popular-movies" ? "movie" : "series";
      const items = await searchNativeFirst(location, {
        kind: k,
        releasedTo: today,
        sort: "popularity",
      });
      return items.length > 0 ? (
        <TitleRow
          title={k === "movie" ? "Popular movies" : "Popular series"}
          tag={`${lang} first`}
          href={browseHref({ kind: k, releasedTo: today })}
          items={items}
        />
      ) : null;
    }
    case "new-movies":
    case "new-series": {
      const k = kind === "new-movies" ? "movie" : "series";
      const items = await searchNativeFirst(location, { kind: k, ...recent });
      return items.length > 0 ? (
        <TitleRow
          title={k === "movie" ? "New movies" : "New series"}
          tag={`Last ${recentWindowDays} days`}
          href={browseHref({ kind: k, ...recent })}
          items={items}
        />
      ) : null;
    }
  }
}

function itemsOf(
  result: Awaited<ReturnType<typeof searchCatalogItems>>,
): CatalogItemSummary[] {
  return result.ok ? result.data.items : [];
}

/** Runs a catalog query twice, in the viewer's language and in all languages, and merges them native first. */
async function searchNativeFirst(
  location: ViewerLocation,
  filters: CatalogItemFilters,
  size = rowSize,
): Promise<CatalogItemSummary[]> {
  const [native, all] = await Promise.all([
    searchCatalogItems({
      ...filters,
      language: location.language,
      pageSize: Math.ceil(size / 2),
    }),
    searchCatalogItems({ ...filters, pageSize: size }),
  ]);
  return nativeFirst(location.language, itemsOf(native), itemsOf(all)).slice(
    0,
    size,
  );
}

async function FeaturedTitle() {
  // Wait for a request: the hero depends on today's date, the viewer's location and live data.
  await connection();
  const location = await getViewerLocation();
  const candidates = (
    await searchNativeFirst(
      location,
      {
        kind: "movie",
        releasedFrom: isoDate(-featuredWindowDays),
        releasedTo: isoDate(),
        sort: "popularity",
      },
      12,
    )
  )
    .filter((i) => isTmdbPath(i.posterPath))
    .slice(0, featuredCount + 3);

  // Details carry the backdrop and overview; keep the titles that have a real backdrop.
  const details = await Promise.all(
    candidates.map((c) => getCatalogItem(c.id)),
  );
  const slides: HeroSlide[] = details
    .filter((d) => d !== null && isTmdbPath(d.backdropPath))
    .slice(0, featuredCount)
    .map((d) => ({
      id: d!.id,
      title: d!.title,
      meta: [
        d!.releaseYear ? String(d!.releaseYear) : null,
        languageName(d!.originalLanguage),
      ].filter((m): m is string => !!m),
      rating: d!.voteCount > 0 ? formatRating(d!.voteAverage) : null,
      overview: d!.overview ?? null,
      backdropPath: d!.backdropPath!,
    }));

  return slides.length > 0 ? (
    <HeroCarousel slides={slides} label="Featured recent releases" />
  ) : (
    <Intro />
  );
}

/** Shown instead of the hero when there are no recent titles (e.g. an empty catalog). */
function Intro() {
  return (
    <section className="rounded-2xl border border-border bg-surface px-6 py-10 sm:px-10 sm:py-14">
      <h2 className="max-w-2xl text-balance text-3xl font-semibold tracking-tight sm:text-4xl">
        What to watch, and where it&apos;s streaming in your country.
      </h2>
      <p className="mt-3 max-w-xl text-muted">
        Movies and series in English, Telugu, Hindi, Tamil, Malayalam and
        Korean.
      </p>
    </section>
  );
}

/** One scrolling line: genres (preferred first), the other languages, and leaving soon; each opens a full list. */
async function Shortcuts() {
  await connection();
  const location = await withPreferredLanguages(await getViewerLocation());
  const [terms, genres] = await Promise.all([
    getVocabularyTerms("genre"),
    withPreferredGenres(homeGenres),
  ]);
  const names = new Map(terms.map((t) => [t.code, t.displayName]));
  const links = [
    ...genres
      .filter((code) => names.has(code))
      .map((code) => ({
        href: browseHref({ genre: code }),
        label: names.get(code)!,
      })),
    ...location.languages
      .filter((l) => l !== location.language)
      .map((l) => ({
        href: browseHref({ language: l, releasedTo: isoDate() }),
        label: languageName(l),
      })),
    { href: "/new-and-leaving?type=leaving", label: "Leaving soon" },
  ];

  return (
    <nav
      aria-label="Explore more"
      className="-mx-4 flex items-center gap-1.5 overflow-x-auto px-4 pb-0.5 [scrollbar-width:none] sm:-mx-6 sm:px-6"
    >
      <span className="mr-1 shrink-0 text-sm font-semibold">Explore</span>
      {links.map((l) => (
        <Link
          key={l.href}
          href={l.href}
          className="inline-flex h-9 shrink-0 items-center whitespace-nowrap rounded-full border border-border bg-surface px-3.5 text-[13px] transition hover:border-accent hover:text-accent"
        >
          {l.label}
        </Link>
      ))}
    </nav>
  );
}
