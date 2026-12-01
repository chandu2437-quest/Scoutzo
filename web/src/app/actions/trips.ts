"use server";

import { apiPost, type Schemas } from "@/lib/api/client";
import { getViewerLocation } from "@/lib/location";
import { maxDays, maxPeople, tripTime, type TripPrefs } from "@/lib/trips";

export type TripDiscovery = Schemas["TripDiscoverResponse"];

const slug = /^[a-z0-9-]{1,80}$/;
const style = /^[a-z]{1,20}$/;

/**
 * Destinations for a trip from the viewer's country. Not personal (no session is sent), and the answer comes from our
 * own catalogue, so searching as the budget moves costs no provider calls. Null on failure.
 */
export async function discoverTrips(prefs: TripPrefs): Promise<TripDiscovery | null> {
  const from = prefs.from?.trim().slice(0, 80);
  if (!from) return null;
  if (!(Number.isInteger(prefs.days) && prefs.days >= 1 && prefs.days <= maxDays)) return null;
  if (!(Number.isInteger(prefs.people) && prefs.people >= 1 && prefs.people <= maxPeople)) return null;
  if (!(prefs.budget > 0) || (prefs.to !== null && !slug.test(prefs.to)) || prefs.styles.some((s) => !style.test(s))) return null;
  try {
    const location = await getViewerLocation();
    return await apiPost<TripDiscovery>("/api/trips/discover", {
      country: location.country,
      origin: { city: from, region: from === location.city ? (location.regionName ?? null) : null },
      destination: prefs.to,
      days: prefs.days,
      people: prefs.people,
      mode: prefs.mode,
      // Always sent as the group total: per person is only how it is shown.
      budget: { amount: Math.round(prefs.budget), basis: "group" },
      styles: prefs.styles,
      startDate: prefs.start,
      maxTravelHours: prefs.maxHours,
      sort: prefs.sort,
    });
  } catch {
    return null;
  }
}

export type TripItineraryAnswer = Schemas["TripItineraryResponse"];

const slotId = /^(stay|d([1-9]|1[0-4])-(breakfast|morning|lunch|afternoon|dinner))$/;
const placeId = /^[A-Za-z0-9_-]{1,300}$/;

/**
 * The day-by-day itinerary for the chosen destination, with the traveller's picks and locks (slot → place id) and the
 * places they replaced. Runs only when asked for (it searches the places provider; the API keeps a destination's places
 * in memory a few minutes, so replacing a stop costs no new search). Not personal; nothing is stored. Null on failure.
 */
export async function planTrip(
  prefs: TripPrefs,
  choices: Record<string, string>,
  avoid: string[],
): Promise<TripItineraryAnswer | null> {
  const from = prefs.from?.trim().slice(0, 80);
  if (!from || !prefs.to || !slug.test(prefs.to)) return null;
  if (!(Number.isInteger(prefs.days) && prefs.days >= 1 && prefs.days <= maxDays)) return null;
  if (!(Number.isInteger(prefs.people) && prefs.people >= 1 && prefs.people <= maxPeople)) return null;
  const picked = Object.entries(choices ?? {}).filter(([slot, id]) => slotId.test(slot) && placeId.test(id)).slice(0, 60);
  const avoided = (avoid ?? []).filter((id) => placeId.test(id)).slice(-60);
  // A start date in the past (an old link) is planned for the next Saturday instead, and the answer says so.
  const today = new Date().toISOString().slice(0, 10);
  const start = prefs.start && /^\d{4}-\d\d-\d\d$/.test(prefs.start) && prefs.start >= today ? prefs.start : null;
  try {
    const location = await getViewerLocation();
    return await apiPost<TripItineraryAnswer>("/api/trips/itinerary", {
      trip: {
        country: location.country,
        origin: { city: from, region: from === location.city ? (location.regionName ?? null) : null },
        destination: prefs.to,
        days: prefs.days,
        people: prefs.people,
        mode: prefs.mode,
        startDate: start,
        maxTravelHours: prefs.maxHours,
      },
      choices: Object.fromEntries(picked),
      avoid: avoided,
      leaveAt: tripTime(prefs.leave, "leave"),
      homeBy: tripTime(prefs.back, "back"),
    });
  } catch {
    return null;
  }
}
