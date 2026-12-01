import type { Schemas } from "@/lib/api/client";
import { emptyDraft, MaxItems, newKey, type BuilderDraft, type BuilderItem } from "@/lib/plan-builder";
import { formatMoney } from "@/lib/trips";

export type TripItinerary = Schemas["TripItineraryResponse"];
export type ItineraryDay = TripItinerary["days"][number];
export type ItineraryItem = ItineraryDay["items"][number];
export type TripPlace = NonNullable<ItineraryItem["place"]>;
export type CostLine = TripItinerary["costs"][number];

/** The traveller's picks and locks (slot → place id) and the places they replaced. Sent with every request; nothing is kept on the server. */
export type Picks = { choices: Record<string, string>; avoid: string[] };

export const noPicks: Picks = { choices: {}, avoid: [] };
export const staySlot = "stay";
const maxAvoid = 60;

/** "2026-12-12T08:00:00" → "08:00". */
export function timePart(local: string | null | undefined): string | null {
  return local && /T\d\d:\d\d/.test(local) ? local.slice(11, 16) : null;
}

/** "2026-12-12T08:00:00" → "2026-12-12". */
export function datePart(local: string | null | undefined): string | null {
  return local && /^\d{4}-\d\d-\d\d/.test(local) ? local.slice(0, 10) : null;
}

/** "08:00" → "8 am", "19:05" → "7:05 pm". */
export function clock(local: string | null | undefined): string {
  const time = timePart(local) ?? (local && /^\d\d:\d\d$/.test(local) ? local : null);
  if (!time) return "";
  const [h, m] = time.split(":").map(Number);
  const hour = h % 12 === 0 ? 12 : h % 12;
  return `${hour}${m === 0 ? "" : `:${String(m).padStart(2, "0")}`} ${h < 12 ? "am" : "pm"}`;
}

/** "Sat 12 Dec" from an ISO date, without time zone drift. */
export function dayLabel(isoDate: string): string {
  const [y, m, d] = isoDate.split("-").map(Number);
  return new Intl.DateTimeFormat("en-GB", { weekday: "short", day: "numeric", month: "short", timeZone: "UTC" }).format(new Date(Date.UTC(y, m - 1, d)));
}

export function legText(leg: NonNullable<ItineraryItem["leg"]>, unit: string): string {
  const far = leg.distanceMeters / (unit === "mi" ? 1609.344 : 1000);
  const distance = far < 0.1 ? "" : ` · ${far < 10 ? far.toFixed(1) : Math.round(far)} ${unit}`;
  return `${leg.minutes} min ${leg.mode === "walk" ? "walk" : "drive"}${distance} (estimate)`;
}

/** The provider's own price range per person, in its words: "$20–30 per person". Null when it publishes none. */
export function priceText(place: TripPlace): string | null {
  const r = place.priceRange;
  if (!r || (r.min == null && r.max == null)) return null;
  if (r.min != null && r.max != null) return `${formatMoney(Number(r.min), r.currency)}–${formatMoney(Number(r.max), r.currency).replace(/^[^\d]+/, "")} per person`;
  return r.min != null ? `From ${formatMoney(Number(r.min), r.currency)} per person` : `Up to ${formatMoney(Number(r.max), r.currency)} per person`;
}

/** A cost line's amount: a range for what is known, "Not priced yet" otherwise. Never a zero. */
export function costText(line: Pick<CostLine, "low" | "high">, currency: string): string {
  if (line.low == null || line.high == null) return "Not priced yet";
  const [low, high] = [Number(line.low), Number(line.high)];
  return low === high ? formatMoney(low, currency) : `${formatMoney(low, currency)}–${formatMoney(high, currency)}`;
}

/** The lines that have no price, by name, for "… not included". */
export function unpriced(costs: CostLine[]): string[] {
  return costs.filter((c) => c.low == null).map((c) => c.label.toLowerCase());
}

/** Swap the place in a slot for another: the new one is a pick (kept from now on), the old one isn't offered again. */
export function replacePick(picks: Picks, slot: string, placeId: string, previous: string | null): Picks {
  const avoid = previous && previous !== placeId && !picks.avoid.includes(previous) ? [...picks.avoid, previous].slice(-maxAvoid) : picks.avoid;
  return { choices: { ...picks.choices, [slot]: placeId }, avoid: avoid.filter((id) => id !== placeId) };
}

/** Lock a slot's current place (kept when anything else changes) or let it go again. */
export function toggleLock(picks: Picks, slot: string, placeId: string): Picks {
  const choices = { ...picks.choices };
  if (choices[slot] === placeId) delete choices[slot];
  else choices[slot] = placeId;
  return { ...picks, choices };
}

export function isLocked(picks: Picks, item: Pick<ItineraryItem, "slot" | "place">): boolean {
  return Boolean(item.place) && picks.choices[item.slot] === item.place!.placeId;
}

const isGooglePlaceId = (id: string) => /^[A-Za-z0-9_-]{10,300}$/.test(id);

function toStep(item: ItineraryItem, startDate: string, unit: string): BuilderItem {
  const start = timePart(item.start);
  const end = timePart(item.end);
  const day = datePart(item.start);
  const minutes = item.start && item.end ? Math.round((Date.parse(`${item.end}Z`) - Date.parse(`${item.start}Z`)) / 60000) : null;
  const notes: string[] = [];
  if (item.leg) notes.push(`${legText(item.leg, unit)} from the previous stop.`);
  if (item.hours === "unverified") notes.push("Opening hours aren't published: check before you go.");
  if (item.hours === "closed") notes.push("May be closed at this time by its regular hours.");
  if (item.note) notes.push(item.note);

  const place = item.place;
  const linkable = place && isGooglePlaceId(place.placeId) && (item.kind === "meal" || item.kind === "activity");
  return {
    key: newKey(),
    id: null,
    kind: item.kind === "meal" ? "restaurant" : item.kind === "activity" ? "activity" : "custom",
    // A stay isn't a restaurant or an activity, so it is named in the title instead of linked as one.
    title: (item.kind === "stay" && place ? `${item.title} at ${place.name}` : item.title).slice(0, 120),
    time: start,
    end,
    day: day && day !== startDate ? day : null,
    place: linkable ? { placeId: place.placeId, name: place.name, kind: item.kind === "meal" ? "restaurant" : "activity" } : null,
    refId: null,
    image: null,
    // No price is carried over: the breakdown's ranges aren't per step, and an unknown cost is never a zero.
    cost: null,
    costBasis: "perPerson",
    quantity: null,
    duration: minutes && minutes > 0 ? minutes : null,
    notes: notes.join(" ").slice(0, 500),
  };
}

/**
 * The itinerary as a Plan Builder draft: a multi-day plan from the first day to the last, each line a step on its own
 * day. Free time isn't a step. The builder holds a limited number of steps, so a long trip keeps its journeys, stay
 * and meals and activities in order and says what was left out.
 */
export function itineraryToDraft(itinerary: TripItinerary, budget: number | null, unit: string): BuilderDraft {
  const days = itinerary.days;
  const last = days[days.length - 1]?.date ?? itinerary.startDate;
  let lines = days.flatMap((d) => d.items).filter((i) => i.kind !== "free");
  let left = 0;
  if (lines.length > MaxItems) {
    const kept = lines.filter((i) => !i.slot.endsWith("-breakfast"));
    left = lines.length - Math.min(kept.length, MaxItems);
    lines = kept.slice(0, MaxItems);
  }

  const name = itinerary.destination.name;
  const notes = [
    "Not a booking: no room, table or ticket is held.",
    itinerary.stay ? `Stay: ${itinerary.stay.name}.` : "",
    left > 0 ? `${left} ${left === 1 ? "step was" : "steps were"} left out to fit the plan (breakfasts first).` : "",
  ];
  const draft = emptyDraft();
  return {
    ...draft,
    name: days.length === 1 ? `Day trip to ${name}` : `${days.length} days in ${name}`,
    date: itinerary.startDate,
    endDate: days.length > 1 ? last : "",
    time: timePart(lines.find((i) => i.start)?.start) ?? "",
    endTime: "",
    people: itinerary.people,
    budget: budget && budget > 0 ? String(Math.round(budget)) : "",
    area: `${name}, ${itinerary.destination.region}`,
    notes: notes.filter(Boolean).join(" "),
    items: lines.map((i) => toStep(i, itinerary.startDate, unit)),
  };
}
