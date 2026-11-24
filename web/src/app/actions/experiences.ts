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
    (input.cuisine !== null && !slug.test(input.cuisine))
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
        titleId: null,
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
