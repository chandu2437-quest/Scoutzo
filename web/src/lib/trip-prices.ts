/**
 * Showing a trip's flight fares and hotel prices from the price provider. Prices are the provider's, shown as found:
 * nothing here estimates, converts or adds one up. Pure functions.
 */
import { metersBetween } from "./workspace";

export type PricedHotel = {
  name: string;
  stars: number | null;
  perNight: number;
  rating: number | null;
  reviews: number | null;
  seller: string | null;
  latitude: number | null;
  longitude: number | null;
};

type Named = { name: string; latitude: number | null; longitude: number | null };

/** Words every hotel name has, which say nothing about which hotel it is. */
const filler = new Set(["hotel", "hotels", "resort", "resorts", "spa", "the", "and", "by", "a", "an", "at", "of", "inn", "suites", "suite", "collection", "luxury"]);

/** The words that identify a hotel: lower case, accents and punctuation dropped, filler words left out. */
export function hotelWords(name: string): string[] {
  const words = name
    .normalize("NFD")
    .replace(/[̀-ͯ]/g, "")
    .toLowerCase()
    .replace(/&/g, " ")
    .replace(/[^a-z0-9]+/g, " ")
    .trim()
    .split(" ")
    .filter((w) => w.length > 0 && !filler.has(w));
  return [...new Set(words)];
}

/** How alike two names are, 0 to 1: shared identifying words over all of them. */
function alike(a: string[], b: string[]): number {
  if (a.length === 0 || b.length === 0) return 0;
  const shared = a.filter((w) => b.includes(w)).length;
  return shared / (a.length + b.length - shared);
}

/**
 * The provider's price for a hotel from another source (the places provider), or null when we can't be sure it is the
 * same hotel: a wrong price is worse than none. Same hotel = within 500 m and at least a third of the identifying
 * words shared; without positions, nearly the same name.
 */
export function matchHotelPrice(hotel: Named, priced: PricedHotel[]): PricedHotel | null {
  const words = hotelWords(hotel.name);
  let best: { hotel: PricedHotel; score: number } | null = null;
  for (const p of priced) {
    const score = alike(words, hotelWords(p.name));
    const located = hotel.latitude != null && hotel.longitude != null && p.latitude != null && p.longitude != null;
    const same = located
      ? score >= 1 / 3 && metersBetween({ latitude: hotel.latitude!, longitude: hotel.longitude! }, { latitude: p.latitude!, longitude: p.longitude! }) <= 500
      : score >= 0.8;
    if (same && (best === null || score > best.score)) best = { hotel: p, score };
  }
  return best?.hotel ?? null;
}

/** "Nonstop", "1 stop", "2 stops". */
export function stopsLabel(stops: number): string {
  return stops <= 0 ? "Nonstop" : stops === 1 ? "1 stop" : `${stops} stops`;
}

/** "1h 10m", "45m", "2h". */
export function flightTime(minutes: number): string {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return h === 0 ? `${m}m` : m === 0 ? `${h}h` : `${h}h ${m}m`;
}

/**
 * "11:25 – 12:35" from the airports' local times as the provider sent them ("2027-01-15T11:25:00"); "+1" when the
 * flight lands on a later date. No time zone is applied: these are already local to each airport.
 */
export function legTimes(departs: string, arrives: string): string {
  const days = Math.round((Date.parse(`${arrives.slice(0, 10)}T00:00:00Z`) - Date.parse(`${departs.slice(0, 10)}T00:00:00Z`)) / 86_400_000);
  return `${departs.slice(11, 16)} – ${arrives.slice(11, 16)}${days > 0 ? ` +${days}` : ""}`;
}
