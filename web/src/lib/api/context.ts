import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";

export type Season = Schemas["SeasonResponse"];
export type Features = Schemas["Features"];

const off: Features = { workspaces: false, seasonalHome: false, trips: false };

/** Which V3 screens are on (FeatureManagement:V3.*). Off when the API can't say, so the existing screens show. */
export async function getFeatures(): Promise<Features> {
  "use cache";
  cacheLife("minutes");
  try {
    return (await apiGet<Features>("/api/context/features")) ?? off;
  } catch {
    return off;
  }
}

/**
 * Holidays, long weekends and today's campaign for a country/state. `today` (the viewer's local date) is part of the cache
 * key, so a campaign starts and ends at local midnight even though the answer is cached for hours.
 */
export async function getSeason(country: string, region: string | null | undefined, timeZone: string, today: string): Promise<Season | null> {
  "use cache";
  cacheLife("hours");
  void today;
  try {
    return await apiGet<Season>("/api/context/season", { country, region: region ?? null, timeZone });
  } catch {
    return null;
  }
}
