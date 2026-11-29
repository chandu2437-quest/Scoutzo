"use server";

import { apiPost, type Schemas } from "@/lib/api/client";
import { getViewerLocation } from "@/lib/location";
import { maxDays, maxPeople, type TripPrefs } from "@/lib/trips";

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
