"use server";

import type { Schemas } from "@/lib/api/client";
import type { PlanDetails } from "@/lib/api/plans";
import { problemMessage, sessionFetch } from "@/lib/api/session";
import { getReleaseCalendar } from "@/lib/api/releases";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";

export type NearbyPlacesResponse = Schemas["NearbyPlacesResponse"];
export type CombinationResponse = Schemas["CombinationResponse"];
export type HomePlacesResponse = Schemas["HomePlacesResponse"];
export type BrowsePlacesResponse = Schemas["BrowsePlacesResponse"];

const uuid = /^[0-9a-f-]{36}$/i;
const cuisineCode = /^[a-z][a-z-]{0,39}$/;

export type PlaceExtras = Schemas["PlaceExtras"];

/**
 * Real places for an idea, near the viewer or in an area. Filters (open now, rating, price, distance) are applied in the
 * browser to these results, so changing them costs no extra provider calls. The position is passed through for this
 * request only: the API rounds it to ~100 m and stores nothing. Returns null on failure.
 */
export async function findPlaces(input: {
  experienceId: string;
  country: string;
  city: string | null;
  area: string | null;
  latitude: number | null;
  longitude: number | null;
  /** Narrows a restaurant idea's search, e.g. "south-indian". One search per cuisine, cached in the browser. */
  cuisine?: string | null;
  /** A combination idea's step (0-based), e.g. 1 = the brunch after the market. */
  step?: number | null;
}): Promise<NearbyPlacesResponse | null> {
  if (!uuid.test(input.experienceId) || (input.cuisine && !cuisineCode.test(input.cuisine))) return null;
  if (input.step != null && !(Number.isInteger(input.step) && input.step >= 0 && input.step <= 9)) return null;
  try {
    const result = await sessionFetch<NearbyPlacesResponse>("/api/discovery/places", {
      method: "POST",
      body: { ...input, area: input.area?.trim() || null, limit: 20 },
    });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}

/** Reviews, description and features for one place: a separate, costlier call made only when the viewer opens "More". */
export async function getPlaceExtras(placeId: string): Promise<PlaceExtras | null> {
  if (!/^[A-Za-z0-9_-]{1,300}$/.test(placeId)) return null;
  try {
    const result = await sessionFetch<PlaceExtras>("/api/discovery/places/extras", { method: "POST", body: { placeId } });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}

/** Venue combinations with a suggested timeline for multi-step ideas (e.g. dinner, then a movie). */
export async function findCombination(input: {
  experienceId: string;
  country: string;
  city: string | null;
  area: string | null;
  latitude: number | null;
  longitude: number | null;
  startTime: string;
  cuisine?: string | null;
}): Promise<CombinationResponse | null> {
  if (!uuid.test(input.experienceId) || !/^\d{2}:\d{2}$/.test(input.startTime) || (input.cuisine && !cuisineCode.test(input.cuisine))) return null;
  try {
    const result = await sessionFetch<CombinationResponse>("/api/discovery/combination", {
      method: "POST",
      body: { ...input, area: input.area?.trim() || null, options: 6 },
    });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}

export type NowShowing = { id: string; title: string; language: string; releaseDate: string };

/**
 * Movies released in cinemas in the viewer's country in the last six weeks (real per-country release dates), their
 * language first. Not a per-cinema listing: Scoutzo has no showtime feed yet.
 */
export async function getNowShowing(): Promise<NowShowing[]> {
  const location = await getViewerLocation();
  const day = (offset: number) => {
    const d = new Date();
    d.setUTCDate(d.getUTCDate() + offset);
    return d.toISOString().slice(0, 10);
  };
  try {
    const calendar = await getReleaseCalendar({ country: location.country, channel: "theatrical", from: day(-42), to: day(0), order: "desc", pageSize: 60 });
    const seen = new Set<string>();
    const all = calendar.items.filter((e) => !seen.has(e.itemId) && seen.add(e.itemId));
    return [...all.filter((e) => e.originalLanguage === location.language), ...all.filter((e) => e.originalLanguage !== location.language)].map((e) => ({
      id: e.itemId,
      title: e.title,
      language: e.originalLanguage,
      releaseDate: e.releaseDate,
    }));
  } catch {
    return [];
  }
}

export type SaveEveningResult = { ok: true; planId: string } | { ok: false; error: string; signedOut?: boolean };

/**
 * Saves one combination as a new plan on the chosen date: one timed step per stop, named after the venue, with the
 * place (id, name and kind), so the plan shows Directions and live details.
 */
export async function saveCombinationAsPlan(input: {
  title: string;
  occasion: string | null;
  date: string;
  stops: { label: string; name: string; startsAt: string; endsAt: string; placeId: string; placeName: string; kind: "restaurant" | "activity" }[];
}): Promise<SaveEveningResult> {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(input.date) || input.stops.length === 0 || input.stops.length > 5) {
    return { ok: false, error: "Couldn't save this plan." };
  }

  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  const created = await sessionFetch<PlanDetails>("/api/plans", {
    method: "POST",
    body: { title: input.title.slice(0, 120), occasion: input.occasion, timeZone: time.timeZone, startDate: input.date, endDate: null, country: location.country },
  });
  if (!created.ok) {
    return { ok: false, error: problemMessage(created, "Couldn't create the plan."), signedOut: created.status === 401 };
  }

  const planId = created.data.plan.id;
  for (const stop of input.stops) {
    const valid = /^\d{2}:\d{2}$/.test(stop.startsAt) && /^\d{2}:\d{2}$/.test(stop.endsAt);
    const endsNextDay = valid && stop.endsAt < stop.startsAt;
    const added = await sessionFetch(`/api/plans/${planId}/items`, {
      method: "POST",
      body: {
        itemType: "custom",
        referenceId: null,
        title: stop.name.slice(0, 120),
        startsAt: valid ? `${input.date}T${stop.startsAt}:00` : null,
        // A late show ending after midnight keeps only its start time (plans don't cross dates yet).
        endsAt: valid && !endsNextDay ? `${input.date}T${stop.endsAt}:00` : null,
        estimatedCost: null,
        notes: null,
        // The place itself (id + name + our kind), so the plan shows what it is, Directions and live details.
        placeId: /^[A-Za-z0-9_-]{1,300}$/.test(stop.placeId) ? stop.placeId : null,
        placeName: stop.placeName.slice(0, 120),
        placeKind: stop.kind,
      },
    });
    if (!added.ok) return { ok: false, error: problemMessage(added, "Couldn't add a stop to the plan.") };
  }

  return { ok: true, planId };
}

/**
 * One of Home's places rows ("food" or "activity"): the API picks the search from the viewer's local time and, when signed in,
 * their recent searches and preferences. Called only when the row scrolls into view; the position (if the browser already
 * allowed it) is passed through for this request only. Returns null on failure.
 */
export async function findHomePlaces(input: { kind: "food" | "activity"; latitude: number | null; longitude: number | null }): Promise<HomePlacesResponse | null> {
  if (input.kind !== "food" && input.kind !== "activity") return null;
  try {
    const location = await getViewerLocation();
    const time = await getViewerTime(location.country);
    const result = await sessionFetch<HomePlacesResponse>("/api/discovery/home-places", {
      method: "POST",
      body: {
        kind: input.kind,
        country: location.country,
        city: location.city ?? null,
        latitude: input.latitude,
        longitude: input.longitude,
        timeZone: time.browserZone ?? null,
      },
    });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}

/**
 * The Restaurants and Activities pages: places near the viewer (position passed through for this request only) or in an area,
 * optionally one cuisine or kind of activity. One provider search per call; the page filters the results itself. Null on failure.
 */
export async function browsePlaces(input: {
  category: "restaurants" | "activities";
  kind: string | null;
  area: string | null;
  latitude: number | null;
  longitude: number | null;
  /** Free text from the header search, e.g. "pizza"; replaces the kind. */
  query?: string | null;
  /** The city the area is in; default the viewer's. Null for an area somewhere else (a trip's destination). */
  city?: string | null;
  /** Only places within this distance of the centre (1–50 km); the answer's `radiusKm` says whether it was applied. */
  radiusKm?: number | null;
  /** The previous answer's `nextCursor`, with the same input, for the next page (one more provider search). */
  cursor?: string | null;
}): Promise<BrowsePlacesResponse | null> {
  if ((input.category !== "restaurants" && input.category !== "activities") || (input.kind && !cuisineCode.test(input.kind))) return null;
  if (input.radiusKm != null && !(input.radiusKm >= 1 && input.radiusKm <= 50)) return null;
  if (input.cursor != null && !/^[\x21-\x7e]{3,2000}$/.test(input.cursor)) return null;
  const query = input.query?.replace(/\s+/g, " ").trim().slice(0, 60) || null;
  try {
    const location = await getViewerLocation();
    const time = await getViewerTime(location.country);
    const result = await sessionFetch<BrowsePlacesResponse>("/api/discovery/places/browse", {
      method: "POST",
      body: {
        category: input.category,
        kind: query ? null : input.kind,
        query,
        country: location.country,
        city: input.city !== undefined ? input.city?.trim().slice(0, 100) || null : (location.city ?? null),
        area: input.area?.trim() || null,
        latitude: input.latitude,
        longitude: input.longitude,
        timeZone: time.browserZone ?? null,
        radiusKm: input.radiusKm ?? null,
        cursor: input.cursor ?? null,
      },
    });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}
