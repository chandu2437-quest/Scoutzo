"use server";

import type { Schemas } from "@/lib/api/client";
import { sessionFetch } from "@/lib/api/session";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";

export type ShowtimesResponse = Schemas["ShowtimesResponse"];
export type BookingLinkResponse = Schemas["BookingLinkResponse"];

const uuid = /^[0-9a-f-]{36}$/i;
const isoDate = /^\d{4}-\d{2}-\d{2}$/;
const providerId = /^[A-Za-z0-9_-]{1,40}$/;

/**
 * Cinemas showing a movie on a date, near the viewer (position for this request only; the API rounds it and stores nothing)
 * or in their city. Null on failure, so the panel can offer Retry.
 */
export async function findShowtimes(input: {
  itemId: string;
  date: string;
  latitude: number | null;
  longitude: number | null;
}): Promise<ShowtimesResponse | null> {
  if (!uuid.test(input.itemId) || !isoDate.test(input.date)) return null;
  try {
    const location = await getViewerLocation();
    const time = await getViewerTime(location.country);
    const result = await sessionFetch<ShowtimesResponse>("/api/discovery/showtimes", {
      method: "POST",
      body: {
        itemId: input.itemId,
        country: location.country,
        city: location.city ?? null,
        latitude: input.latitude,
        longitude: input.longitude,
        date: input.date,
        timeZone: time.timeZone,
      },
    });
    return result.ok ? result.data : null;
  } catch {
    return null;
  }
}

/** The provider's booking page for one screening, checked now. Opening it never records a purchase. */
export async function getBookingLink(input: {
  filmId: string;
  cinemaId: string;
  date: string;
  start: string;
  latitude: number;
  longitude: number;
}): Promise<BookingLinkResponse | null> {
  if (!providerId.test(input.filmId) || !providerId.test(input.cinemaId) || !isoDate.test(input.date) || !/^\d{2}:\d{2}$/.test(input.start)) {
    return null;
  }
  try {
    const location = await getViewerLocation();
    const result = await sessionFetch<BookingLinkResponse>("/api/discovery/showtimes/booking-link", {
      method: "POST",
      body: { ...input, country: location.country },
    });
    // Only https links are followed (the API checks too).
    return result.ok && (result.data.url === null || result.data.url.startsWith("https://")) ? result.data : null;
  } catch {
    return null;
  }
}
