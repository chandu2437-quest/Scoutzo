import "server-only";

import { cacheLife } from "next/cache";

import type { Schemas } from "./client";
import { apiGet, apiPost } from "./client";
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

export type LiveDataCoverage = Schemas["LiveDataCoverage"];
export type LiveDataSupport = Schemas["LiveDataSupport"];

/**
 * Which live data (events, showtimes, booking links, ticket prices) a licensed provider supplies in a country. Not personal,
 * so cached; null when the API is unreachable (pages then show their fallback).
 */
export async function getLiveData(country: string): Promise<LiveDataCoverage | null> {
  "use cache";
  cacheLife("minutes");
  return apiGet<LiveDataCoverage>(`/api/discovery/live-data?country=${encodeURIComponent(country)}`);
}

/** The provider for one capability in a country, or null when nobody supplies it. */
export async function liveDataProvider(country: string, capability: LiveDataSupport["capability"]): Promise<LiveDataSupport | null> {
  const coverage = await getLiveData(country);
  return coverage?.capabilities.find((c) => c.capability === capability && c.supported) ?? null;
}

export type NowShowing = Schemas["NowShowingResponse"];

/**
 * Movies showing at cinemas in a city, from the licensed showtimes provider (MovieGlu), as catalog titles, most popular
 * first. Per country and city (never the viewer's position), so it is cached: about one provider request per city an
 * hour. Null when unsupported, without a city or on failure (lists then use release dates only).
 */
export async function getNowShowing(country: string, city: string | null | undefined): Promise<NowShowing | null> {
  "use cache";
  cacheLife("hours");
  if (!city) return null;
  try {
    const result = await apiPost<NowShowing>("/api/discovery/now-showing", { country, city, latitude: null, longitude: null });
    return result?.supported ? result : null;
  } catch {
    return null;
  }
}

export type WeatherNow = Schemas["WeatherNow"];

/**
 * Weather now for a city (not the viewer's position, so it can be cached): conditions, rain in the next hours, sunset,
 * air quality, official warnings as issued and one suggestion. Null when unsupported, without a city or on failure.
 */
export async function getWeatherNow(country: string, region: string | null | undefined, city: string | null | undefined, timeZone: string | null): Promise<WeatherNow | null> {
  "use cache";
  cacheLife("minutes");
  if (!city) return null;
  try {
    const result = await apiPost<WeatherNow>("/api/discovery/weather", {
      country,
      region: region ?? null,
      city,
      latitude: null,
      longitude: null,
      timeZone,
    });
    return result?.supported && result.temperatureC != null ? result : null;
  } catch {
    return null;
  }
}
