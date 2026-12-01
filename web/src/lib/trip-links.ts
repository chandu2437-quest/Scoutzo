/**
 * Links out to check prices for a trip (hotels, flights, rental cars) on the sites that sell them, carrying the trip's
 * dates and party size. Scoutzo shows no price of its own here: it has no licensed price feed yet, so the price is
 * whatever the site shows when the traveller opens it. These are plain public search links (no partnership, no
 * commission). Pure functions.
 */
import { maxDays } from "./trips";

export type TripDates = { start: string; end: string };
export type OutLink = { site: string; label: string; href: string };

const iso = /^\d{4}-\d{2}-\d{2}$/;
const day = (value: string) => new Date(`${value}T00:00:00Z`);
const toIso = (d: Date) => d.toISOString().slice(0, 10);

/** `days` later, counting the first day: a 4-day trip leaving on the 12th returns on the 15th. */
export function returnDate(start: string, days: number): string {
  const d = day(start);
  d.setUTCDate(d.getUTCDate() + Math.max(1, days) - 1);
  return toIso(d);
}

/** The trip's length for a leaving and returning date, or null when they aren't a trip of 1–14 days. */
export function daysBetween(start: string, end: string): number | null {
  if (!iso.test(start) || !iso.test(end)) return null;
  const days = Math.round((day(end).getTime() - day(start).getTime()) / 86_400_000) + 1;
  return days >= 1 && days <= maxDays ? days : null;
}

/** The dates to send to booking sites: only when a leaving date is set and it isn't in the past. */
export function tripDates(start: string | null, days: number, today: string): TripDates | null {
  return start && iso.test(start) && start >= today ? { start, end: returnDate(start, days) } : null;
}

/** "Sat 12 Dec – Tue 15 Dec". */
export function datesLabel(dates: TripDates): string {
  const f = new Intl.DateTimeFormat("en-GB", { weekday: "short", day: "numeric", month: "short", timeZone: "UTC" });
  return dates.start === dates.end ? f.format(day(dates.start)) : `${f.format(day(dates.start))} – ${f.format(day(dates.end))}`;
}

const kayak = (country: string) => (country === "IN" ? "https://www.kayak.co.in" : "https://www.kayak.com");

/** A night's stay needs a checkout the next day even for a day trip's "hotel" search. */
function stayDates(dates: TripDates): TripDates {
  return dates.start === dates.end ? { start: dates.start, end: returnDate(dates.start, 2) } : dates;
}

/** Hotels: one named hotel, or every hotel in the place when `hotel` is null. */
export function hotelLinks(hotel: string | null, place: string, dates: TripDates | null, people: number): OutLink[] {
  const what = hotel ? `${hotel}, ${place}` : place;
  const booking = new URLSearchParams({ ss: what, group_adults: String(Math.min(30, Math.max(1, people))), no_rooms: String(Math.max(1, Math.ceil(people / 2))) });
  const stay = dates ? stayDates(dates) : null;
  if (stay) {
    booking.set("checkin", stay.start);
    booking.set("checkout", stay.end);
  }
  const google = new URLSearchParams({ q: `${hotel ?? "hotels"} ${hotel ? "" : "in "}${place}${stay ? ` ${stay.start} to ${stay.end}` : ""}`.replace(/\s+/g, " ").trim() });
  return [
    { site: "Booking.com", label: "Booking.com", href: `https://www.booking.com/searchresults.html?${booking}` },
    { site: "Google Hotels", label: "Google Hotels", href: `https://www.google.com/travel/search?${google}` },
  ];
}

/**
 * Flights from the traveller's city to the destination's airport. Google Flights reads the words; Kayak needs both
 * airport codes, so it is offered only when the starting city's airport is known.
 */
export function flightLinks(from: string, fromCode: string | null, toCode: string, dates: TripDates | null, people: number, country: string): OutLink[] {
  const words = `Flights from ${fromCode ?? from} to ${toCode}${dates ? ` on ${dates.start}${dates.end !== dates.start ? ` through ${dates.end}` : ""}` : ""}`;
  const links: OutLink[] = [{ site: "Google Flights", label: "Google Flights", href: `https://www.google.com/travel/flights?${new URLSearchParams({ q: words })}` }];
  if (fromCode && dates && fromCode !== toCode) {
    const back = dates.end !== dates.start ? `/${dates.end}` : "";
    links.push({ site: "Kayak", label: "Kayak", href: `${kayak(country)}/flights/${fromCode}-${toCode}/${dates.start}${back}/${Math.min(9, Math.max(1, people))}adults` });
  }
  return links;
}

/** Rental cars picked up in a place ("Austin, Texas"), for the trip's dates. Kayak's car search needs dates. */
export function carLinks(place: string, dates: TripDates | null, country: string): OutLink[] {
  if (!dates) {
    return [{ site: "Google", label: "Search rental cars", href: `https://www.google.com/search?${new URLSearchParams({ q: `car rental in ${place}` })}` }];
  }
  const drop = stayDates(dates);
  return [{ site: "Kayak", label: "Kayak", href: `${kayak(country)}/cars/${encodeURIComponent(place.replace(/, /g, ","))}/${drop.start}/${drop.end}` }];
}
