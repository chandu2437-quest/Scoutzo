"use server";

import type { Schemas } from "@/lib/api/client";
import { sessionFetch } from "@/lib/api/session";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";

export type GenerateResponse = Schemas["GenerateResponse"];
export type ExperienceCandidate = Schemas["ExperienceCandidate"];
export type CandidateStep = Schemas["CandidateStep"];

export type PlanPreferences = {
  templateSlug: string;
  /** "YYYY-MM-DD"; null = today. */
  date: string | null;
  /** "HH:mm"; null = the earliest that works. */
  start: string | null;
  partySize: number;
  /** A total for the group in the market's currency; null = no budget. */
  budget: number | null;
  mode: "car" | "walk" | "scooter";
  cuisine: string | null;
  /** Dinner & a movie: the film (catalog id); null = the most popular one showing nearby. */
  titleId: string | null;
  /** At-home movie night: a genre code (e.g. "comedy"); null = any. */
  genre?: string | null;
};

export type GenerateResult =
  | { ok: true; data: GenerateResponse }
  | { ok: false; error: string; retry: boolean };

const slug = /^[a-z0-9-]{1,60}$/;
const isoDate = /^\d{4}-\d{2}-\d{2}$/;
const hhmm = /^([01]\d|2[0-3]):[0-5]\d$/;

/**
 * Up to three real itineraries for a template, in the viewer's city and time zone (from their cookies; never a precise
 * position). Nothing is stored: the answer lives in the page. Failures come back as a message with whether Retry helps.
 */
export async function generateExperience(input: PlanPreferences): Promise<GenerateResult> {
  if (
    !slug.test(input.templateSlug) ||
    (input.date !== null && !isoDate.test(input.date)) ||
    (input.start !== null && !hhmm.test(input.start)) ||
    !Number.isInteger(input.partySize) ||
    input.partySize < 1 ||
    input.partySize > 20 ||
    (input.budget !== null && !(input.budget > 0)) ||
    !["car", "walk", "scooter"].includes(input.mode) ||
    (input.cuisine !== null && !slug.test(input.cuisine)) ||
    (input.titleId !== null && !/^[0-9a-f-]{36}$/i.test(input.titleId)) ||
    (input.genre != null && !slug.test(input.genre))
  ) {
    return { ok: false, error: "Some choices aren't valid. Please check them and try again.", retry: false };
  }
  try {
    const location = await getViewerLocation();
    if (!location.city) return { ok: false, error: "Choose your city first, so we can plan with places near you.", retry: false };
    const time = await getViewerTime(location.country);
    const result = await sessionFetch<GenerateResponse>("/api/discovery/generate", {
      method: "POST",
      body: {
        templateSlug: input.templateSlug,
        country: location.country,
        region: location.region ?? null,
        city: location.city,
        latitude: null,
        longitude: null,
        // Only the browser's own zone; otherwise the API works it out from the state or country.
        timeZone: time.browserZone,
        date: input.date,
        start: input.start,
        end: null,
        partySize: input.partySize,
        budget: input.budget,
        mode: input.mode,
        cuisine: input.cuisine,
        titleId: input.titleId,
        // At-home movie night puts films in the viewer's language first.
        language: location.language,
        genre: input.genre ?? null,
      },
    });
    if (result.ok) return { ok: true, data: result.data };
    if (result.status === 429) return { ok: false, error: "Lots of planning going on right now. Please try again in a minute.", retry: true };
    if (result.status === 400) {
      const first = Object.values(result.problem?.errors ?? {})[0]?.[0];
      return { ok: false, error: first ?? "Some choices aren't valid. Please check them and try again.", retry: false };
    }
    return { ok: false, error: "We couldn't put plans together just now.", retry: true };
  } catch {
    return { ok: false, error: "We couldn't put plans together just now.", retry: true };
  }
}

export type ReplaceStepResponse = Schemas["ReplaceStepResponse"];
export type StepAlternative = Schemas["StepAlternative"];

export type AlternativesQuery = {
  templateSlug: string;
  stepKey: string;
  mode: PlanPreferences["mode"];
  cuisine: string | null;
  stops: { key: string; start: string; end: string; placeId: string | null; latitude: number; longitude: number }[];
  exclude: string[];
};

const localStamp = /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/;

/** Other venues for one step, the other stops locked (POST /api/discovery/replace-step). Nothing is stored. */
export async function findAlternatives(input: AlternativesQuery): Promise<{ ok: true; data: ReplaceStepResponse } | { ok: false; error: string }> {
  const fine =
    slug.test(input.templateSlug) &&
    slug.test(input.stepKey) &&
    ["car", "walk", "scooter"].includes(input.mode) &&
    (input.cuisine === null || slug.test(input.cuisine)) &&
    input.stops.length > 0 &&
    input.stops.length <= 10 &&
    input.stops.every(
      (s) =>
        slug.test(s.key) &&
        localStamp.test(s.start) &&
        localStamp.test(s.end) &&
        (s.placeId === null || (s.placeId.length > 0 && s.placeId.length <= 300)) &&
        Math.abs(s.latitude) <= 90 &&
        Math.abs(s.longitude) <= 180,
    ) &&
    input.exclude.length <= 50 &&
    input.exclude.every((x) => x.length > 0 && x.length <= 300);
  if (!fine) return { ok: false, error: "This plan can't be changed here. Plan it again and try once more." };
  try {
    const location = await getViewerLocation();
    if (!location.city) return { ok: false, error: "Choose your city first." };
    const time = await getViewerTime(location.country);
    const result = await sessionFetch<ReplaceStepResponse>("/api/discovery/replace-step", {
      method: "POST",
      body: {
        templateSlug: input.templateSlug,
        country: location.country,
        region: location.region ?? null,
        city: location.city,
        latitude: null,
        longitude: null,
        timeZone: time.browserZone,
        mode: input.mode,
        cuisine: input.cuisine,
        stepKey: input.stepKey,
        stops: input.stops,
        exclude: input.exclude,
      },
    });
    if (result.ok) return { ok: true, data: result.data };
    if (result.status === 429) return { ok: false, error: "Lots of planning going on right now. Please try again in a minute." };
    return { ok: false, error: "Other options couldn't be loaded just now. Please try again." };
  } catch {
    return { ok: false, error: "Other options couldn't be loaded just now. Please try again." };
  }
}
