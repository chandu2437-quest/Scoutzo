import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";

export type TripOptions = Schemas["TripOptions"];
export type Destination = Schemas["Destination"];
export type TripDiscovery = Schemas["TripDiscoverResponse"];
export type TripCandidate = Schemas["TripCandidate"];

/** What the trip controls offer in a country (currency, budget bounds, styles, ways to travel). Null where trips aren't offered. */
export async function getTripOptions(country: string): Promise<TripOptions | null> {
  "use cache";
  cacheLife("hours");
  try {
    return await apiGet<TripOptions>("/api/trips/options", { country });
  } catch {
    return null;
  }
}

/** The country's destination catalogue, for the From / To pickers. Empty when the API can't answer. */
export async function getDestinations(country: string): Promise<Destination[]> {
  "use cache";
  cacheLife("hours");
  try {
    return (await apiGet<Destination[]>("/api/trips/destinations", { country })) ?? [];
  } catch {
    return [];
  }
}
