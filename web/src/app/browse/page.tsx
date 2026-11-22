import type { Metadata } from "next";
import Form from "next/form";
import Link from "next/link";
import { Suspense } from "react";
import { ItemCard } from "@/components/item-card";
import {
  getContentKinds,
  getVocabularyTerms,
  searchCatalogItems,
  type CatalogItemFilters,
  type ContentKind,
  type PagedCatalogItems,
  type TaxonomyTerm,
} from "@/lib/api/catalog";
import { languages } from "@/lib/languages";
import { describeFilters } from "./describe";
import { browseHref, parseFilters } from "./filters";

export const metadata: Metadata = { title: "Browse" };

export default function BrowsePage(props: PageProps<"/browse">) {
  return (
    <div className="space-y-6">
      {/* searchParams are request-time data, so everything that depends on them (including the heading) streams in here. */}
      <Suspense fallback={<BrowseSkeleton />}>
        <BrowseContent searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

async function BrowseContent({ searchParams }: Pick<PageProps<"/browse">, "searchParams">) {
  const filters = parseFilters(await searchParams);
  const [result, kinds, genres] = await Promise.all([
    searchCatalogItems(filters),
    getContentKinds(),
    getVocabularyTerms("genre"),
  ]);

  const { title, chips } = describeFilters(filters, genres, kinds);
  const href = browseHref(filters);

  return (
    <>
      <header className="space-y-3">
        <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
          <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
          {result.ok && (
            <p className="text-sm text-muted">
              {result.data.totalCount.toLocaleString("en-US")} {result.data.totalCount === 1 ? "title" : "titles"}
            </p>
          )}
        </div>
        {chips.length > 0 && (
          <ul aria-label="Active filters" className="flex flex-wrap items-center gap-2">
            {chips.map((chip) => (
              <li key={chip.label}>
                <Link
                  href={chip.removeHref}
                  aria-label={`Remove filter: ${chip.label}`}
                  className="inline-flex items-center gap-1.5 rounded-full border border-accent/50 bg-accent/10 px-3 py-1 text-sm text-fg hover:border-accent"
                >
                  {chip.label}
                  <span aria-hidden className="text-muted">×</span>
                </Link>
              </li>
            ))}
            <li>
              <Link href="/browse" className="px-2 text-sm text-muted hover:text-accent">
                Clear all
              </Link>
            </li>
          </ul>
        )}
      </header>

      {/* One search bar always visible; the full filter form (kind, language, genre, years, rating, sort) folds away. */}
      <Form action="/browse" role="search" className="flex items-center gap-2">
        {filters.releasedFrom && <input type="hidden" name="releasedFrom" value={filters.releasedFrom} />}
        {filters.releasedTo && <input type="hidden" name="releasedTo" value={filters.releasedTo} />}
        {filters.genre && <input type="hidden" name="genre" value={filters.genre} />}
        {filters.language && <input type="hidden" name="language" value={filters.language} />}
        {filters.kind && <input type="hidden" name="kind" value={filters.kind} />}
        <input key={href} name="q" type="search" defaultValue={filters.q} placeholder="Search titles…" aria-label="Search titles" className={`${fieldClass} min-w-0 flex-1`} />
        <button type="submit" className="h-10 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90">
          Search
        </button>
      </Form>
      <details key={href} className="group rounded-xl border border-border bg-surface/50">
        <summary className="flex cursor-pointer list-none items-center gap-2 px-4 py-3 text-sm font-medium text-muted hover:text-fg [&::-webkit-details-marker]:hidden">
          <span aria-hidden className="transition-transform group-open:rotate-90">›</span>
          Filters &amp; sort
        </summary>
        <FilterBar filters={filters} kinds={kinds} genres={genres} />
      </details>

      {result.ok ? (
        <Results filters={filters} data={result.data} />
      ) : (
        <InvalidFilters errors={result.errors} />
      )}
    </>
  );
}

const fieldClass =
  "h-10 rounded-lg border border-border bg-surface px-3 text-sm text-fg outline-none focus:border-accent";

function FilterBar({ filters, kinds, genres }: { filters: CatalogItemFilters; kinds: ContentKind[]; genres: TaxonomyTerm[] }) {
  return (
    // key: remount on navigation so the uncontrolled fields pick up the new URL values.
    <Form key={browseHref(filters)} action="/browse" className="flex flex-wrap items-end gap-3 border-t border-border p-4">
      {/* Release-date limits come from home-page rows; keep them when other filters change. */}
      {filters.releasedFrom && <input type="hidden" name="releasedFrom" value={filters.releasedFrom} />}
      {filters.releasedTo && <input type="hidden" name="releasedTo" value={filters.releasedTo} />}
      <Field label="Search" className="min-w-48 flex-1">
        <input name="q" type="search" defaultValue={filters.q} placeholder="Title…" className={`${fieldClass} w-full`} />
      </Field>
      <Field label="Kind">
        <select name="kind" defaultValue={filters.kind ?? ""} className={fieldClass}>
          <option value="">Any</option>
          {kinds.map((k) => (
            <option key={k.code} value={k.code}>
              {k.displayName}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Language">
        <select name="language" defaultValue={filters.language ?? ""} className={fieldClass}>
          <option value="">Any</option>
          {Object.entries(languages).map(([code, name]) => (
            <option key={code} value={code}>
              {name}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Genre">
        <select name="genre" defaultValue={filters.genre ?? ""} className={fieldClass}>
          <option value="">Any</option>
          {genres.map((g) => (
            <option key={g.code} value={g.code}>
              {g.displayName}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Year from">
        <input name="yearFrom" type="number" inputMode="numeric" min={1900} max={2100} defaultValue={filters.yearFrom} className={`${fieldClass} w-24`} />
      </Field>
      <Field label="Year to">
        <input name="yearTo" type="number" inputMode="numeric" min={1900} max={2100} defaultValue={filters.yearTo} className={`${fieldClass} w-24`} />
      </Field>
      <Field label="Rating">
        <select name="minRating" defaultValue={filters.minRating?.toString() ?? ""} className={fieldClass}>
          <option value="">Any</option>
          {[6, 7, 8, 9].map((r) => (
            <option key={r} value={r}>
              {r}+
            </option>
          ))}
        </select>
      </Field>
      <Field label="Sort">
        <select name="sort" defaultValue={filters.sort ?? "popularity"} className={fieldClass}>
          <option value="popularity">Popular</option>
          <option value="rating">Top rated</option>
          <option value="newest">Newest</option>
          <option value="title">Title A–Z</option>
        </select>
      </Field>
      <div className="flex gap-2">
        <button type="submit" className="h-10 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90">
          Apply
        </button>
        <Link href="/browse" className="grid h-10 place-items-center rounded-lg px-3 text-sm text-muted hover:text-fg">
          Reset
        </Link>
      </div>
    </Form>
  );
}

function Field({ label, className, children }: { label: string; className?: string; children: React.ReactNode }) {
  return (
    <label className={`flex flex-col gap-1 ${className ?? ""}`}>
      <span className="text-xs font-medium text-muted">{label}</span>
      {children}
    </label>
  );
}

function Results({ filters, data }: { filters: CatalogItemFilters; data: PagedCatalogItems }) {
  if (data.items.length === 0) {
    return (
      <div className="rounded-xl border border-border bg-surface p-10 text-center">
        <p className="font-medium">No titles match these filters.</p>
        <Link href="/browse" className="mt-2 inline-block text-sm text-accent hover:underline">
          Clear filters
        </Link>
      </div>
    );
  }

  const totalPages = Math.max(1, Math.ceil(data.totalCount / data.pageSize));

  return (
    <section aria-label="Results" className="space-y-6">
      <ul className="grid grid-cols-2 gap-x-4 gap-y-6 sm:grid-cols-4 lg:grid-cols-6">
        {data.items.map((item) => (
          <li key={item.id}>
            <ItemCard item={item} />
          </li>
        ))}
      </ul>
      {totalPages > 1 && (
        <nav aria-label="Pagination" className="flex items-center justify-center gap-3 text-sm">
          <PageLink filters={filters} page={data.page - 1} disabled={data.page <= 1}>
            ← Previous
          </PageLink>
          <span className="text-muted">
            Page {data.page} of {totalPages}
          </span>
          <PageLink filters={filters} page={data.page + 1} disabled={data.page >= totalPages}>
            Next →
          </PageLink>
        </nav>
      )}
    </section>
  );
}

function PageLink({ filters, page, disabled, children }: { filters: CatalogItemFilters; page: number; disabled: boolean; children: React.ReactNode }) {
  const className = "rounded-lg border border-border px-3 py-1.5";
  if (disabled) {
    return <span className={`${className} cursor-not-allowed opacity-40`}>{children}</span>;
  }
  return (
    <Link href={browseHref({ ...filters, page })} className={`${className} hover:border-accent`}>
      {children}
    </Link>
  );
}

function InvalidFilters({ errors }: { errors: Record<string, string[]> }) {
  const messages = Object.values(errors).flat();
  return (
    <div role="alert" className="rounded-xl border border-danger/40 bg-danger/10 p-5 text-sm">
      <p className="font-medium text-danger">Some filters aren&apos;t valid:</p>
      <ul className="mt-2 list-inside list-disc text-fg">
        {(messages.length ? messages : ["Please check the filters and try again."]).map((m) => (
          <li key={m}>{m}</li>
        ))}
      </ul>
    </div>
  );
}

function BrowseSkeleton() {
  return (
    <div className="space-y-6" aria-busy="true" aria-label="Loading titles">
      <div className="h-8 w-64 animate-pulse rounded bg-surface" />
      <div className="h-11 animate-pulse rounded-xl bg-surface" />
      <div className="grid grid-cols-2 gap-x-4 gap-y-6 sm:grid-cols-4 lg:grid-cols-6">
        {Array.from({ length: 12 }, (_, i) => (
          <div key={i} className="space-y-2">
            <div className="aspect-[2/3] animate-pulse rounded-lg bg-surface" />
            <div className="h-3 w-3/4 animate-pulse rounded bg-surface" />
          </div>
        ))}
      </div>
    </div>
  );
}
