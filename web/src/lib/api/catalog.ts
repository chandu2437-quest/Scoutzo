import "server-only";

import { cacheLife } from "next/cache";
import { ApiError, apiGet, type Schemas, type ValidationProblem } from "./client";

export type CatalogItemSummary = Schemas["CatalogItemSummary"];
export type CatalogItemTerm = Schemas["CatalogItemTerm"];
export type ContentKind = Schemas["ContentKindDto"];
export type Vocabulary = Schemas["VocabularyDto"];
export type TaxonomyTerm = Schemas["TaxonomyTermDto"];
export type PagedCatalogItems = Schemas["PagedResultOfCatalogItemSummary"];

/**
 * The API types `attributes` as a .NET JsonObject, which OpenAPI describes as an empty object.
 * Widen it here until the backend publishes a better schema.
 */
export type CatalogItemDetails = Omit<Schemas["CatalogItemDetails"], "attributes"> & {
  attributes: Record<string, unknown> | null;
};

export const catalogSorts = ["popularity", "rating", "newest", "title"] as const;
export type CatalogSort = (typeof catalogSorts)[number];

export type CatalogItemFilters = {
  q?: string;
  kind?: string;
  language?: string;
  genre?: string;
  yearFrom?: number;
  yearTo?: number;
  /** Inclusive release-date range, yyyy-MM-dd. Items without a release date are excluded. */
  releasedFrom?: string;
  releasedTo?: string;
  minRating?: number;
  sort?: CatalogSort;
  page?: number;
  pageSize?: number;
};

export type SearchResult =
  | { ok: true; data: PagedCatalogItems }
  | { ok: false; errors: Record<string, string[]> };

// Catalog data changes slowly, so every read is cached for a few minutes. Arguments are part of the cache key.

export async function searchCatalogItems(filters: CatalogItemFilters): Promise<SearchResult> {
  "use cache";
  cacheLife("minutes");
  try {
    const data = await apiGet<PagedCatalogItems>("/api/catalog/items", filters);
    return { ok: true, data: data! };
  } catch (error) {
    if (error instanceof ApiError && error.status === 400) {
      return { ok: false, errors: (error.problem as ValidationProblem | undefined)?.errors ?? {} };
    }
    throw error;
  }
}

export async function getCatalogItem(id: string): Promise<CatalogItemDetails | null> {
  "use cache";
  cacheLife("minutes");
  return apiGet<CatalogItemDetails>(`/api/catalog/items/${encodeURIComponent(id)}`);
}

export async function getContentKinds(): Promise<ContentKind[]> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<ContentKind[]>("/api/catalog/kinds")) ?? [];
}

export async function getVocabularies(): Promise<Vocabulary[]> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<Vocabulary[]>("/api/catalog/vocabularies")) ?? [];
}

export async function getVocabularyTerms(code: string): Promise<TaxonomyTerm[]> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<TaxonomyTerm[]>(`/api/catalog/vocabularies/${encodeURIComponent(code)}/terms`)) ?? [];
}
