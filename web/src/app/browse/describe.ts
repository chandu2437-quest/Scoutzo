import type { CatalogItemFilters, ContentKind, TaxonomyTerm } from "@/lib/api/catalog";
import { languageName } from "@/lib/languages";
import { browseHref } from "./filters";

export type FilterChip = { label: string; removeHref: string };

/** Plural nouns for content kinds; unknown kinds fall back to their display name. */
const kindPlural: Record<string, string> = { movie: "movies", series: "series" };

/**
 * Names a browse result after its filters ("Telugu thriller movies", "Recent series", "Results for “rrr”")
 * and lists each active filter as a chip that links to the same page without it.
 */
export function describeFilters(filters: CatalogItemFilters, genres: TaxonomyTerm[], kinds: ContentKind[]) {
  const genre = filters.genre ? (genres.find((g) => g.code === filters.genre)?.displayName ?? filters.genre) : undefined;
  const kind = filters.kind ? (kinds.find((k) => k.code === filters.kind)?.displayName ?? filters.kind) : undefined;
  const language = filters.language ? languageName(filters.language) : undefined;
  const years = yearLabel(filters.yearFrom, filters.yearTo);

  const chips: FilterChip[] = [];
  const without = (...keys: (keyof CatalogItemFilters)[]) => {
    const rest: CatalogItemFilters = { ...filters, page: undefined };
    for (const key of keys) delete rest[key];
    return browseHref(rest);
  };
  if (filters.q) chips.push({ label: `“${filters.q}”`, removeHref: without("q") });
  if (genre) chips.push({ label: genre, removeHref: without("genre") });
  if (language) chips.push({ label: language, removeHref: without("language") });
  if (kind) chips.push({ label: kind, removeHref: without("kind") });
  if (years) chips.push({ label: years, removeHref: without("yearFrom", "yearTo") });
  if (filters.releasedFrom) chips.push({ label: "Released recently", removeHref: without("releasedFrom") });
  if (filters.minRating) chips.push({ label: `Rated ${filters.minRating}+`, removeHref: without("minRating") });

  return { title: titleFor(), chips, hasFilters: chips.length > 0 };

  function titleFor(): string {
    if (filters.q) return `Results for “${filters.q}”`;
    if (chips.length === 0 || (chips.length === 1 && filters.releasedTo && !filters.releasedFrom)) return "Browse all titles";

    const noun = filters.kind ? (kindPlural[filters.kind] ?? kind!.toLowerCase()) : "titles";
    const words = [filters.releasedFrom ? "recent" : undefined, language, genre?.toLowerCase(), noun].filter(Boolean);
    const title = words.join(" ");
    const withYears = years ? `${title} ${yearPhrase(years)}` : title;
    return withYears.charAt(0).toUpperCase() + withYears.slice(1);
  }
}

/** "2020s" → "from the 2020s", "Before 2000" → "before 2000", "2026" → "from 2026". */
function yearPhrase(label: string): string {
  if (label.startsWith("Before")) return label.toLowerCase();
  return /^\d{4}s$/.test(label) ? `from the ${label}` : `from ${label}`;
}

function yearLabel(from?: number, to?: number): string | undefined {
  if (from && to) {
    if (from === to) return String(from);
    if (from % 10 === 0 && to === from + 9) return `${from}s`;
    return `${from}–${to}`;
  }
  if (from) return `${from} onwards`;
  if (to) return `Before ${to + 1}`;
  return undefined;
}
