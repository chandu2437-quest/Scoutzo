import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";

export type ItemAvailability = Schemas["ItemAvailability"];
export type Offer = Schemas["Offer"];
export type AccessType = Schemas["AccessType"];
export type Provider = Schemas["ProviderDto"];
export type AvailabilityChange = Schemas["AvailabilityChange"];
export type AvailabilityChangeType = Schemas["AvailabilityChangeType"];
export type PagedAvailabilityChanges = Schemas["PagedResultOfAvailabilityChange"];

// Availability changes more often than catalog metadata, so it gets a short cache lifetime.

export async function getItemAvailability(itemId: string, country: string): Promise<ItemAvailability | null> {
  "use cache";
  cacheLife("minutes");
  return apiGet<ItemAvailability>(`/api/availability/items/${encodeURIComponent(itemId)}`, { country });
}

export async function getProviders(country: string): Promise<Provider[]> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<Provider[]>("/api/availability/providers", { country })) ?? [];
}

export type ChangeFilters = {
  country: string;
  type?: AvailabilityChangeType;
  since?: string;
  page?: number;
  pageSize?: number;
};

export async function getAvailabilityChanges(filters: ChangeFilters): Promise<PagedAvailabilityChanges> {
  "use cache";
  cacheLife("minutes");
  return (await apiGet<PagedAvailabilityChanges>("/api/availability/changes", filters))!;
}
