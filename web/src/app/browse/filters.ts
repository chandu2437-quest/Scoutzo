import { catalogSorts, type CatalogItemFilters, type CatalogSort } from "@/lib/api/catalog";

type RawSearchParams = Record<string, string | string[] | undefined>;

function first(value: string | string[] | undefined): string | undefined {
  const v = Array.isArray(value) ? value[0] : value;
  return v?.trim() ? v.trim() : undefined;
}

function int(value: string | string[] | undefined): number | undefined {
  const v = first(value);
  return v !== undefined && /^\d+$/.test(v) ? Number(v) : undefined;
}

function isoDate(value: string | string[] | undefined): string | undefined {
  const v = first(value);
  return v !== undefined && /^\d{4}-\d{2}-\d{2}$/.test(v) ? v : undefined;
}

function decimal(value: string | string[] | undefined): number | undefined {
  const v = first(value);
  return v !== undefined && /^\d+(\.\d+)?$/.test(v) ? Number(v) : undefined;
}

/**
 * Turns the URL query into API filters. Malformed numbers are dropped; range checks are left to the API,
 * which answers 400 with field errors that the page displays.
 */
export function parseFilters(params: RawSearchParams): CatalogItemFilters {
  const sort = first(params.sort);
  return {
    q: first(params.q),
    kind: first(params.kind),
    language: first(params.language),
    genre: first(params.genre),
    yearFrom: int(params.yearFrom),
    yearTo: int(params.yearTo),
    releasedFrom: isoDate(params.releasedFrom),
    releasedTo: isoDate(params.releasedTo),
    minRating: decimal(params.minRating),
    sort: catalogSorts.includes(sort as CatalogSort) ? (sort as CatalogSort) : undefined,
    page: int(params.page),
  };
}

/** Builds a /browse URL for the given filters, omitting empty values. */
export function browseHref(filters: CatalogItemFilters): string {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(filters)) {
    if (value !== undefined && value !== "" && !(key === "page" && value === 1)) {
      query.set(key, String(value));
    }
  }
  const qs = query.toString();
  return qs ? `/browse?${qs}` : "/browse";
}
