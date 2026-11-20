import type { Metadata } from "next";
import Link from "next/link";
import { notFound } from "next/navigation";
import { Suspense } from "react";
import { Backdrop, Poster } from "@/components/poster";
import { WhereToWatch } from "@/components/where-to-watch";
import { getItemAvailability } from "@/lib/api/availability";
import { getCatalogItem, getVocabularies, type CatalogItemDetails, type CatalogItemTerm, type Vocabulary } from "@/lib/api/catalog";
import { getMarkets, resolveMarket } from "@/lib/api/reference";
import { formatDate, formatRating, formatRuntime, titleCase } from "@/lib/format";
import { languageName } from "@/lib/languages";

export async function generateMetadata(props: PageProps<"/title/[id]">): Promise<Metadata> {
  const { id } = await props.params;
  const item = await getCatalogItem(id);
  return item ? { title: item.title, description: item.overview ?? undefined } : { title: "Not found" };
}

export default function TitlePage(props: PageProps<"/title/[id]">) {
  return (
    <Suspense fallback={<TitleSkeleton />}>
      <TitleContent params={props.params} searchParams={props.searchParams} />
    </Suspense>
  );
}

async function TitleContent({ params, searchParams }: Pick<PageProps<"/title/[id]">, "params" | "searchParams">) {
  const { id } = await params;
  const [item, vocabularies] = await Promise.all([getCatalogItem(id), getVocabularies()]);
  if (!item) notFound();

  const runtime = formatRuntime(item.runtimeMinutes);
  const releaseDate = formatDate(item.releaseDate);

  return (
    <article className="space-y-10">
      <Backdrop path={item.backdropPath} />
      <div className="grid gap-8 md:grid-cols-[260px_1fr]">
        <div className="mx-auto w-48 md:w-full">
          <Poster id={item.id} title={item.title} path={item.posterPath} sizes="(min-width: 768px) 260px, 192px" priority />
        </div>

        <div className="space-y-5">
          <header className="space-y-2">
            <p className="text-xs font-medium uppercase tracking-wider text-accent">{item.kind}</p>
            <h1 className="text-balance text-3xl font-semibold tracking-tight sm:text-4xl">{item.title}</h1>
            {item.originalTitle !== item.title && (
              <p className="text-muted" lang={item.originalLanguage}>
                {item.originalTitle}
              </p>
            )}
            <p className="flex flex-wrap items-center gap-x-2 gap-y-1 text-sm text-muted">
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
              <span className="inline-flex items-center gap-1 text-fg">
                <span aria-hidden className="text-accent">★</span>
                <span className="font-semibold">{formatRating(item.voteAverage)}</span>
                <span className="text-muted">({item.voteCount.toLocaleString("en-US")} votes)</span>
              </span>
            </p>
          </header>

          {item.genres.length > 0 && (
            <ul className="flex flex-wrap gap-2">
              {item.genres.map((g) => (
                <li key={g}>
                  <Link href={`/browse?genre=${g}`} className="rounded-full border border-border px-3 py-1 text-xs hover:border-accent">
                    {item.terms.find((t) => t.vocabulary === "genre" && t.code === g)?.displayName ?? titleCase(g)}
                  </Link>
                </li>
              ))}
            </ul>
          )}

          {item.overview && <p className="max-w-3xl leading-relaxed">{item.overview}</p>}

          {/* Its own boundary: switching country re-renders only this section. */}
          <Suspense fallback={<div className="h-48 animate-pulse rounded-xl bg-surface" aria-label="Loading where to watch" />}>
            <WhereToWatchSection itemId={item.id} searchParams={searchParams} />
          </Suspense>
        </div>
      </div>

      <div className="grid gap-6 lg:grid-cols-3">
        <Tags terms={item.terms} vocabularies={vocabularies} />
        <Facts item={item} releaseDate={releaseDate} />
      </div>
    </article>
  );
}

async function WhereToWatchSection({ itemId, searchParams }: { itemId: string } & Pick<PageProps<"/title/[id]">, "searchParams">) {
  const { country } = await searchParams;
  const markets = await getMarkets();
  const market = resolveMarket(markets, country);
  if (!market) return null;

  const availability = await getItemAvailability(itemId, market.country);
  if (!availability) {
    // No availability source covers this title yet. Say so rather than guess.
    return (
      <section aria-labelledby="where-to-watch" className="rounded-xl border border-border bg-surface p-5">
        <h2 id="where-to-watch" className="font-semibold">
          Where to watch
        </h2>
        <p className="mt-2 text-sm text-muted">
          Streaming availability for this title isn&apos;t connected yet. We only show providers from a verified data feed.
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

function Dot() {
  return <span aria-hidden>·</span>;
}

function Tags({ terms, vocabularies }: { terms: CatalogItemTerm[]; vocabularies: Vocabulary[] }) {
  // Genres are already shown as chips above; group the descriptive tags by vocabulary.
  const groups = vocabularies
    .filter((v) => v.code !== "genre")
    .map((v) => ({ vocabulary: v, terms: terms.filter((t) => t.vocabulary === v.code) }))
    .filter((g) => g.terms.length > 0);

  return (
    <section className="rounded-xl border border-border bg-surface p-5 lg:col-span-2">
      <h2 className="font-semibold">What it&apos;s like</h2>
      {groups.length === 0 ? (
        <p className="mt-2 text-sm text-muted">No descriptive tags yet.</p>
      ) : (
        <dl className="mt-4 space-y-3">
          {groups.map(({ vocabulary, terms }) => (
            <div key={vocabulary.code} className="grid grid-cols-[96px_1fr] items-start gap-3">
              <dt className="pt-1 text-xs font-medium text-muted">{vocabulary.displayName}</dt>
              <dd className="flex flex-wrap gap-2">
                {terms.map((t) => (
                  <span
                    key={`${t.code}-${t.source}`}
                    className="inline-flex items-center gap-1.5 rounded-full bg-surface-2 px-3 py-1 text-xs"
                    title={t.source === "ai" ? `AI-suggested · ${Math.round(t.confidence * 100)}% confidence` : `Source: ${t.source}`}
                  >
                    {t.displayName}
                    {t.source === "ai" && <span className="rounded bg-accent/15 px-1 text-[10px] font-semibold uppercase text-accent">AI</span>}
                  </span>
                ))}
              </dd>
            </div>
          ))}
        </dl>
      )}
      <p className="mt-4 text-xs text-muted">Tags marked AI are suggestions and may be imperfect.</p>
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

function Facts({ item, releaseDate }: { item: CatalogItemDetails; releaseDate: string | null }) {
  const attributes = Object.entries(item.attributes ?? {}).filter(([, v]) => v !== null && typeof v !== "object");
  const externalIds = Object.entries(item.externalIds);

  return (
    <section className="rounded-xl border border-border bg-surface p-5">
      <h2 className="font-semibold">Details</h2>
      <dl className="mt-4 space-y-2 text-sm">
        {releaseDate && <Fact label={item.kind === "series" ? "First aired" : "Released"} value={releaseDate} />}
        {attributes.map(([key, value]) => (
          <Fact key={key} label={titleCase(key)} value={typeof value === "string" ? titleCase(value) : String(value)} />
        ))}
      </dl>
      {externalIds.length > 0 && (
        <div className="mt-4 flex flex-wrap gap-2 border-t border-border pt-4">
          {externalIds.map(([source, value]) => {
            const href = externalLink(source, value);
            const label = source.toUpperCase();
            return href ? (
              <a key={source} href={href} target="_blank" rel="noreferrer" className="rounded-md border border-border px-2 py-1 text-xs hover:border-accent">
                {label} ↗
              </a>
            ) : (
              <span key={source} className="rounded-md border border-border px-2 py-1 text-xs text-muted">
                {label}: {value}
              </span>
            );
          })}
        </div>
      )}
    </section>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4">
      <dt className="text-muted">{label}</dt>
      <dd className="text-right">{value}</dd>
    </div>
  );
}

function TitleSkeleton() {
  return (
    <div className="grid gap-8 md:grid-cols-[260px_1fr]" aria-busy="true" aria-label="Loading title">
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
