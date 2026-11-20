import type { Metadata } from "next";
import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { CategoryMenus, CategoryMenusFallback } from "@/components/category-menus";
import { HeroCarousel, type HeroSlide } from "@/components/hero-carousel";
import { LocationPrompt } from "@/components/location-prompt";
import { isTmdbPath } from "@/components/poster";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import { getCatalogItem, getVocabularyTerms, searchCatalogItems, type CatalogItemFilters, type CatalogItemSummary } from "@/lib/api/catalog";
import { getReleaseCalendar } from "@/lib/api/releases";
import { formatRating, formatShortDate } from "@/lib/format";
import { languageName } from "@/lib/languages";
import { getViewerLocation, type ViewerLocation } from "@/lib/location";
import { isoDate, nativeFirst, releaseToItem } from "@/lib/release-items";
import { browseHref } from "../browse/filters";

/** Genres shown as rows, in this order (only those with titles appear). */
const homeGenres = ["action", "thriller", "drama", "comedy", "romance", "crime", "family", "science-fiction", "mystery", "horror"];

/** Hero slides: the most popular movies released in this many days. */
const featuredWindowDays = 90;
const featuredCount = 5;

/** "Recent" rows and their "See all" pages cover titles released in this many days, up to today. */
const recentWindowDays = 90;

/** "Now in theatres": theatrical releases in the viewer's country within this many days. */
const nowPlayingDays = 42;
const comingSoonDays = 60;

/** Items per row. */
const rowSize = 16;

export const metadata: Metadata = {
  title: "Movies & shows",
  description: "What's in theatres in your country, what's coming, and popular movies and series in your language.",
};

export default function MoviesPage() {
  return (
    <div className="space-y-12">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="space-y-1">
          <h1 className="text-3xl font-semibold tracking-tight">Movies &amp; shows</h1>
          <p className="text-muted">In theatres and popular in your country and language.</p>
        </div>
        <Link href="/discover/movie-night" className="shrink-0 text-sm text-muted hover:text-accent">
          Plan a movie night →
        </Link>
        <nav aria-label="Filter movies and series" className="-mx-3 flex w-full flex-wrap items-center gap-0.5">
          <Suspense fallback={<CategoryMenusFallback />}>
            <CategoryMenus />
          </Suspense>
          <Link href="/browse" className="rounded-full px-3 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg">
            Browse all
          </Link>
          <Link href="/releases" className="rounded-full px-3 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg">
            Release calendar
          </Link>
        </nav>
      </header>

      <Suspense fallback={<div className="h-[26rem] animate-pulse rounded-2xl bg-surface sm:h-[30rem]" aria-label="Loading featured titles" />}>
        <FeaturedTitle />
      </Suspense>

      <Suspense fallback={null}>
        <LocationPromptSlot />
      </Suspense>

      <Suspense fallback={<TitleRowSkeleton rows={3} />}>
        <LocalRows />
      </Suspense>

      <Suspense fallback={<TitleRowSkeleton rows={2} />}>
        <RecentReleases />
      </Suspense>

      <Suspense fallback={<TitleRowSkeleton rows={3} />}>
        <GenreRows />
      </Suspense>

      <Link href="/new-and-leaving?type=leaving" className="group block rounded-xl border border-border bg-surface p-5 hover:border-accent">
        <h2 className="text-sm font-semibold group-hover:text-accent">Leaving soon →</h2>
        <p className="mt-1 text-sm text-muted">Titles about to leave services in your country, with confirmed and estimated dates labelled.</p>
      </Link>
    </div>
  );
}

function itemsOf(result: Awaited<ReturnType<typeof searchCatalogItems>>): CatalogItemSummary[] {
  return result.ok ? result.data.items : [];
}

/** Runs a catalog query twice, in the viewer's language and in all languages, and merges them native first. */
async function searchNativeFirst(location: ViewerLocation, filters: CatalogItemFilters, size = rowSize): Promise<CatalogItemSummary[]> {
  const [native, all] = await Promise.all([
    searchCatalogItems({ ...filters, language: location.language, pageSize: Math.ceil(size / 2) }),
    searchCatalogItems({ ...filters, pageSize: size }),
  ]);
  return nativeFirst(location.language, itemsOf(native), itemsOf(all)).slice(0, size);
}

async function FeaturedTitle() {
  // Wait for a request: the hero depends on today's date, the viewer's location and live data.
  await connection();
  const location = await getViewerLocation();
  const candidates = (
    await searchNativeFirst(location, { kind: "movie", releasedFrom: isoDate(-featuredWindowDays), releasedTo: isoDate(), sort: "popularity" }, 12)
  )
    .filter((i) => isTmdbPath(i.posterPath))
    .slice(0, featuredCount + 3);

  // Details carry the backdrop and overview; keep the titles that have a real backdrop.
  const details = await Promise.all(candidates.map((c) => getCatalogItem(c.id)));
  const slides: HeroSlide[] = details
    .filter((d) => d !== null && isTmdbPath(d.backdropPath))
    .slice(0, featuredCount)
    .map((d) => ({
      id: d!.id,
      title: d!.title,
      meta: [d!.releaseYear ? String(d!.releaseYear) : null, languageName(d!.originalLanguage)].filter((m): m is string => !!m),
      rating: d!.voteCount > 0 ? formatRating(d!.voteAverage) : null,
      overview: d!.overview ?? null,
      backdropPath: d!.backdropPath!,
    }));

  return slides.length > 0 ? <HeroCarousel slides={slides} label="Featured recent releases" /> : <Intro />;
}

/** Shown instead of the hero when there are no recent titles (e.g. an empty catalog). */
function Intro() {
  return (
    <section className="rounded-2xl border border-border bg-surface px-6 py-10 sm:px-10 sm:py-14">
      <h2 className="max-w-2xl text-balance text-3xl font-semibold tracking-tight sm:text-4xl">
        What to watch, and where it&apos;s streaming in your country.
      </h2>
      <p className="mt-3 max-w-xl text-muted">Movies and series in English, Telugu, Hindi, Tamil, Malayalam and Korean.</p>
    </section>
  );
}

/** While the location is only a guess, offer to detect it. */
async function LocationPromptSlot() {
  const { markets, ...location } = await getViewerLocation();
  if (location.source === "gps" || location.source === "manual") return null;
  return <LocationPrompt location={location} markets={markets} />;
}

/** Rows for the viewer's country and language: cinemas (real per-country data) and popularity by language. */
async function LocalRows() {
  await connection();
  const location = await getViewerLocation();
  const { country, countryName, language } = location;
  const today = isoDate();
  const releasedTo = today;
  const recent = { releasedFrom: isoDate(-recentWindowDays), releasedTo, sort: "newest" as const };
  const otherLanguages = location.languages.filter((l) => l !== language).slice(0, 2);

  const [nowPlaying, comingSoon, popularNative, newNative, ...popularOthers] = await Promise.all([
    getReleaseCalendar({ country, channel: "theatrical", from: isoDate(-nowPlayingDays), to: today, order: "desc", pageSize: 60 }),
    getReleaseCalendar({ country, channel: "theatrical", from: isoDate(1), to: isoDate(comingSoonDays), order: "asc", pageSize: 60 }),
    searchCatalogItems({ language, releasedTo, sort: "popularity", pageSize: rowSize }),
    searchCatalogItems({ language, ...recent, pageSize: rowSize }),
    ...otherLanguages.map((l) => searchCatalogItems({ language: l, releasedTo, sort: "popularity", pageSize: rowSize })),
  ]);

  const nowItems = nativeFirst(language, nowPlaying.items.map((e) => releaseToItem(e, formatShortDate(e.releaseDate)))).slice(0, rowSize);
  const soonItems = nativeFirst(language, comingSoon.items.map((e) => releaseToItem(e, `Opens ${formatShortDate(e.releaseDate)}`))).slice(0, rowSize);
  const placeLabel = location.city ? `${location.city}, ${countryName}` : countryName;

  return (
    <div className="space-y-10">
      {nowItems.length > 0 && (
        <TitleRow
          title={`Now in theatres in ${countryName}`}
          subtitle={`Released in ${countryName} cinemas in the last ${nowPlayingDays} days · ${location.languageName} first`}
          href={`/releases?country=${country}&when=now`}
          items={nowItems}
        />
      )}
      {soonItems.length > 0 && (
        <TitleRow
          title={`Coming soon to theatres in ${countryName}`}
          subtitle="Upcoming dates can still change"
          href={`/releases?country=${country}&when=upcoming`}
          items={soonItems}
        />
      )}
      {itemsOf(popularNative).length > 0 && (
        <TitleRow
          title={`Popular in ${location.languageName}`}
          subtitle={`Picked for ${placeLabel}`}
          href={browseHref({ language, releasedTo })}
          items={itemsOf(popularNative)}
        />
      )}
      {itemsOf(newNative).length > 0 && (
        <TitleRow title={`New in ${location.languageName}`} href={browseHref({ language, ...recent })} items={itemsOf(newNative)} />
      )}
      {otherLanguages.map((l, i) =>
        itemsOf(popularOthers[i]).length > 0 ? (
          <TitleRow key={l} title={`Popular in ${languageName(l)}`} href={browseHref({ language: l, releasedTo })} items={itemsOf(popularOthers[i])} />
        ) : null,
      )}
    </div>
  );
}

async function RecentReleases() {
  await connection();
  const location = await getViewerLocation();
  const recent = { releasedFrom: isoDate(-recentWindowDays), releasedTo: isoDate(), sort: "newest" as const };
  const [movies, series] = await Promise.all([
    searchNativeFirst(location, { kind: "movie", ...recent }),
    searchNativeFirst(location, { kind: "series", ...recent }),
  ]);

  return (
    <div className="space-y-10">
      {movies.length > 0 && <TitleRow title="Recent movies" href={browseHref({ kind: "movie", ...recent })} items={movies} />}
      {series.length > 0 && <TitleRow title="New series" href={browseHref({ kind: "series", ...recent })} items={series} />}
    </div>
  );
}

async function GenreRows() {
  await connection();
  const location = await getViewerLocation();
  const releasedTo = isoDate();
  const terms = await getVocabularyTerms("genre");
  const names = new Map(terms.map((t) => [t.code, t.displayName]));

  const rows = await Promise.all(
    homeGenres
      .filter((code) => names.has(code))
      .map(async (code) => ({
        code,
        name: names.get(code)!,
        items: await searchNativeFirst(location, { genre: code, releasedTo, sort: "popularity" }, 12),
      })),
  );

  return (
    <div className="space-y-10">
      <section aria-labelledby="genres" className="space-y-3">
        <h2 id="genres" className="text-lg font-semibold tracking-tight">
          Browse by genre
        </h2>
        <ul className="flex flex-wrap gap-2">
          {terms.map((t) => (
            <li key={t.code}>
              <Link
                href={browseHref({ genre: t.code })}
                className="block rounded-full border border-border bg-surface px-3 py-1.5 text-sm hover:border-accent hover:text-accent"
              >
                {t.displayName}
              </Link>
            </li>
          ))}
        </ul>
      </section>

      {rows
        .filter((r) => r.items.length > 0)
        .map((r) => (
          <TitleRow key={r.code} title={r.name} href={browseHref({ genre: r.code })} items={r.items} />
        ))}
    </div>
  );
}
