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
}): Promise<NearbyPlacesResponse | null> {
  if (!uuid.test(input.experienceId) || (input.cuisine && !cuisineCode.test(input.cuisine))) return null;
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
 * address and the Google Maps link in its notes.
 */
export async function saveCombinationAsPlan(input: {
  title: string;
  occasion: string | null;
  date: string;
  stops: { label: string; name: string; startsAt: string; endsAt: string; address: string | null; mapsUrl: string }[];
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
        title: `${stop.label}: ${stop.name}`.slice(0, 120),
        startsAt: valid ? `${input.date}T${stop.startsAt}:00` : null,
        // A late show ending after midnight keeps only its start time (plans don't cross dates yet).
        endsAt: valid && !endsNextDay ? `${input.date}T${stop.endsAt}:00` : null,
        estimatedCost: null,
        notes: [stop.address, stop.mapsUrl].filter(Boolean).join(" · ").slice(0, 1000),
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
