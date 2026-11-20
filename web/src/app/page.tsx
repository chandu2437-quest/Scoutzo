import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { HeroCarousel, type HeroSlide } from "@/components/hero-carousel";
import { isTmdbPath } from "@/components/poster";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import { getCatalogItem, getVocabularyTerms, searchCatalogItems, type CatalogItemSummary } from "@/lib/api/catalog";
import { browseHref } from "./browse/filters";
import { formatRating } from "@/lib/format";
import { languageName } from "@/lib/languages";

/** Genres shown as home rows, in this order (only those with titles appear). */
const homeGenres = ["action", "thriller", "drama", "comedy", "romance", "crime", "family", "science-fiction", "mystery", "horror"];

/** Hero slides: the most popular movies released in this many days. */
const featuredWindowDays = 90;
const featuredCount = 5;

export default function HomePage() {
  return (
    <div className="space-y-12">
      <h1 className="sr-only">Quest: what to watch, and where it&apos;s streaming in your country</h1>
      <Suspense fallback={<div className="h-[26rem] animate-pulse rounded-2xl bg-surface sm:h-[30rem]" aria-label="Loading featured titles" />}>
        <FeaturedTitle />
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

/** Today (UTC) shifted by some days, as yyyy-MM-dd. Call only after `connection()`: it reads the clock. */
function isoDate(offsetDays = 0): string {
  const date = new Date();
  date.setUTCDate(date.getUTCDate() + offsetDays);
  return date.toISOString().slice(0, 10);
}

function itemsOf(result: Awaited<ReturnType<typeof searchCatalogItems>>): CatalogItemSummary[] {
  return result.ok ? result.data.items : [];
}

async function FeaturedTitle() {
  // Wait for a request: the hero depends on today's date and live data, and builds must not need the API.
  await connection();
  const recent = await searchCatalogItems({
    kind: "movie",
    releasedFrom: isoDate(-featuredWindowDays),
    releasedTo: isoDate(),
    sort: "popularity",
    pageSize: 12,
  });

  // Details carry the backdrop and overview; keep the titles that have a real backdrop.
  const candidates = itemsOf(recent).filter((i) => isTmdbPath(i.posterPath)).slice(0, featuredCount + 3);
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

/** "Recent" rows and their "See all" pages cover titles released in this many days, up to today. */
const recentWindowDays = 90;

async function RecentReleases() {
  await connection();
  const recent = { releasedFrom: isoDate(-recentWindowDays), releasedTo: isoDate(), sort: "newest" as const };
  const [movies, series] = await Promise.all([
    searchCatalogItems({ kind: "movie", ...recent, pageSize: 16 }),
    searchCatalogItems({ kind: "series", ...recent, pageSize: 16 }),
  ]);

  return (
    <div className="space-y-10">
      {itemsOf(movies).length > 0 && (
        <TitleRow title="Recent movies" href={browseHref({ kind: "movie", ...recent })} items={itemsOf(movies)} />
      )}
      {itemsOf(series).length > 0 && (
        <TitleRow title="New series" href={browseHref({ kind: "series", ...recent })} items={itemsOf(series)} />
      )}
    </div>
  );
}

async function GenreRows() {
  await connection();
  const releasedTo = isoDate();
  const terms = await getVocabularyTerms("genre");
  const names = new Map(terms.map((t) => [t.code, t.displayName]));

  const rows = await Promise.all(
    homeGenres
      .filter((code) => names.has(code))
      .map(async (code) => ({
        code,
        name: names.get(code)!,
        items: itemsOf(await searchCatalogItems({ genre: code, releasedTo, sort: "popularity", pageSize: 12 })),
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
