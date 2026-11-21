import "server-only";

import { cacheLife } from "next/cache";

import type { Schemas } from "./client";
import { apiGet } from "./client";
import { sessionFetch } from "./session";

export type RecommendRequest = Schemas["RecommendRequest"];
export type RecommendResponse = Schemas["RecommendResponse"];
export type Recommendation = Schemas["Recommendation"];

/**
 * Ranked ideas with reasons. Sent with the viewer's session (saved ideas personalise the order), so never cached.
 * Returns null when the API rejects the request or is unreachable, so pages can show a friendly message.
 */
export async function recommend(request: Partial<RecommendRequest> & { occasion: string }): Promise<RecommendResponse | null> {
  const body: RecommendRequest = {
    country: null,
    timeZone: null,
    setting: null,
    goodFor: null,
    maxCost: null,
    maxMinutes: null,
    interests: null,
    limit: null,
    ...request,
  };
  try {
    const result = await sessionFetch<RecommendResponse>("/api/discovery/recommend", { method: "POST", body });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}

export type PlaceKinds = Schemas["PlaceKindsResponse"];

/** The cuisines and kinds of activity the Restaurants and Activities pages offer (public; cached). */
export async function getPlaceKinds(): Promise<PlaceKinds> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<PlaceKinds>("/api/discovery/places/kinds")) ?? { cuisines: [], activities: [] };
}
