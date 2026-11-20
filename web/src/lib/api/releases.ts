import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";

export type ReleaseCalendarEntry = Schemas["ReleaseCalendarEntry"];
export type ReleaseChannel = Schemas["ReleaseChannel"];
export type ItemReleases = Schemas["ItemReleases"];
export type PagedReleaseCalendar = Schemas["PagedResultOfReleaseCalendarEntry"];

export type ReleaseCalendarFilters = {
  country: string;
  channel?: ReleaseChannel;
  /** yyyy-MM-dd, inclusive. */
  from: string;
  to: string;
  language?: string;
  order?: "asc" | "desc";
  page?: number;
  pageSize?: number;
};

// Release dates are refreshed by imports, so calendars are cached briefly.

export async function getReleaseCalendar(filters: ReleaseCalendarFilters): Promise<PagedReleaseCalendar> {
  "use cache";
  cacheLife("minutes");
  return (await apiGet<PagedReleaseCalendar>("/api/releases/calendar", filters))!;
}

export async function getItemReleases(itemId: string, country: string): Promise<ItemReleases | null> {
  "use cache";
  cacheLife("minutes");
  return apiGet<ItemReleases>(`/api/releases/items/${encodeURIComponent(itemId)}`, { country });
}
