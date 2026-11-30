import { describe, expect, it } from "vitest";
import { MaxItems } from "@/lib/plan-builder";
import {
  clock,
  costText,
  dayLabel,
  isLocked,
  itineraryToDraft,
  legText,
  noPicks,
  priceText,
  replacePick,
  toggleLock,
  unpriced,
  type ItineraryItem,
  type TripItinerary,
  type TripPlace,
} from "@/lib/trip-itinerary";

const place = (id: string, name: string, extra: Partial<TripPlace> = {}): TripPlace => ({
  placeId: id,
  name,
  category: "Restaurant",
  address: null,
  latitude: 30.27,
  longitude: -97.74,
  rating: 4.5,
  ratingCount: 1200,
  priceLevel: null,
  priceRange: null,
  mapsUrl: `https://maps.example/${id}`,
  photo: null,
  hoursLine: null,
  ...extra,
});

const item = (slot: string, kind: string, title: string, start: string | null, end: string | null, extra: Partial<ItineraryItem> = {}): ItineraryItem => ({
  slot,
  kind,
  title,
  start,
  end,
  place: null,
  hours: null,
  note: null,
  leg: null,
  alternatives: [],
  chosen: false,
  ...extra,
});

function trip(days: number): TripItinerary {
  const list = Array.from({ length: days }, (_, i) => {
    const n = i + 1;
    const date = `2026-12-${String(11 + n).padStart(2, "0")}`;
    const at = (t: string) => `${date}T${t}:00`;
    const items: ItineraryItem[] = [];
    if (n === 1) items.push(item("d1-out", "travel", "Drive to Austin", at("08:00"), at("11:05"), { note: "About 2 h 50 min drive each way (HERE route), plus 15 min of breaks." }));
    else items.push(item(`d${n}-breakfast`, "meal", "Breakfast", at("08:30"), at("09:15"), { place: place(`ChIJbreakfast${n}xx`, `Cafe ${n}`), hours: "open" }));
    items.push(
      item(`d${n}-lunch`, "meal", "Lunch", at("12:30"), at("13:30"), {
        place: place(`ChIJlunch${n}xxxxx`, `Lunch ${n}`),
        hours: "unverified",
        leg: { minutes: 12, distanceMeters: 900, mode: "walk", source: "estimate" },
      }),
      item(`d${n}-afternoon`, "activity", "Afternoon activity", at("14:00"), at("16:30"), { place: place(`ChIJsight${n}xxxxx`, `Sight ${n}`, { category: "Museum" }), hours: "open" }),
    );
    if (n === 1) items.push(item("d1-checkin", "stay", "Check in", at("16:45"), at("17:15"), { place: place("ChIJhotelxxxxxxx", "Fairmont Austin", { category: "Hotel" }) }));
    if (n > 1 && n < days) items.push(item(`d${n}-free`, "free", "Free time", at("16:30"), at("18:45")));
    if (n < days) items.push(item(`d${n}-dinner`, "meal", "Dinner", at("19:00"), at("20:15"), { place: place(`ChIJdinner${n}xxxx`, `Dinner ${n}`), hours: "open" }));
    if (n === days) items.push(item(`d${n}-home`, "travel", "Drive home to Dallas", at("14:15"), at("17:20")));
    return { day: n, date, title: n === 1 ? "Travel out" : n === days ? "Head home" : "Explore", items };
  });
  return {
    origin: { label: "Dallas", source: "catalogue" },
    destination: { id: "x", slug: "austin", name: "Austin", region: "Texas", country: "US", latitude: 30.267, longitude: -97.743, styles: ["city"], minNights: 1, maxNights: 4, bestMonths: [3], summary: "", airport: null },
    startDate: "2026-12-12",
    startDateAssumed: false,
    people: 4,
    travel: { mode: "drive", distanceKm: 293, oneWayMinutes: 170, isEstimate: false, label: "About 2 h 50 min drive each way", searchUrl: null, roadKm: 314, routeProvider: "HERE" },
    stay: place("ChIJhotelxxxxxxx", "Fairmont Austin", { category: "Hotel" }),
    stayOptions: [],
    days: list,
    costs: [
      { component: "fuel", label: "Fuel", low: 40, high: 55, status: "estimate", basis: "Round trip" },
      { component: "stay", label: "Stay", low: null, high: null, status: "notPriced", basis: "3 nights" },
      { component: "food", label: "Food", low: 280, high: 440, status: "provider", basis: "4 of 10 meals" },
      { component: "activities", label: "Activities", low: null, high: null, status: "notPriced", basis: "" },
    ],
    knownLow: 320,
    knownHigh: 495,
    currency: "USD",
    budget: null,
    warnings: [],
    assumptions: [],
    placesSource: "Google Maps",
    distanceUnit: "mi",
  } as TripItinerary;
}

describe("itinerary text", () => {
  it("formats times, days and hops", () => {
    expect(clock("2026-12-12T08:00:00")).toBe("8 am");
    expect(clock("2026-12-12T19:05:00")).toBe("7:05 pm");
    expect(clock("2026-12-12T12:30:00")).toBe("12:30 pm");
    expect(clock("2026-12-12T00:15:00")).toBe("12:15 am");
    expect(clock(null)).toBe("");
    expect(dayLabel("2026-12-12")).toBe("Sat 12 Dec");
    expect(legText({ minutes: 12, distanceMeters: 900, mode: "walk", source: "estimate" }, "mi")).toBe("12 min walk · 0.6 mi (estimate)");
    expect(legText({ minutes: 9, distanceMeters: 4200, mode: "drive", source: "estimate" }, "km")).toBe("9 min drive · 4.2 km (estimate)");
  });

  it("shows a price only when the provider publishes one, and never a zero for an unknown cost", () => {
    expect(priceText(place("a", "A"))).toBeNull();
    expect(priceText(place("a", "A", { priceRange: { min: 20, max: 30, currency: "USD" } }))).toBe("$20–30 per person");
    expect(priceText(place("a", "A", { priceRange: { min: 400, max: 800, currency: "INR" } }))).toBe("₹400–800 per person");
    expect(priceText(place("a", "A", { priceRange: { min: 100, max: null, currency: "USD" } }))).toBe("From $100 per person");
    expect(costText({ low: 40, high: 55 }, "USD")).toBe("$40–$55");
    expect(costText({ low: 50, high: 50 }, "USD")).toBe("$50");
    expect(costText({ low: null, high: null }, "USD")).toBe("Not priced yet");
    expect(unpriced(trip(4).costs)).toEqual(["stay", "activities"]);
  });
});

describe("picks", () => {
  it("replacing keeps the new place and stops offering the old one", () => {
    const once = replacePick(noPicks, "d2-lunch", "new", "old");
    expect(once).toEqual({ choices: { "d2-lunch": "new" }, avoid: ["old"] });
    // Going back to the old place takes it off the avoid list.
    expect(replacePick(once, "d2-lunch", "old", "new")).toEqual({ choices: { "d2-lunch": "old" }, avoid: ["new"] });
    // Changing the stay has nothing to avoid.
    expect(replacePick(noPicks, "stay", "hotel", null)).toEqual({ choices: { stay: "hotel" }, avoid: [] });
  });

  it("locks and unlocks a slot's place", () => {
    const line = { slot: "d2-lunch", place: place("p1", "P") };
    const locked = toggleLock(noPicks, "d2-lunch", "p1");
    expect(isLocked(locked, line)).toBe(true);
    expect(isLocked(locked, { slot: "d2-lunch", place: place("p2", "Q") })).toBe(false);
    expect(isLocked(toggleLock(locked, "d2-lunch", "p1"), line)).toBe(false);
    expect(isLocked(locked, { slot: "d2-lunch", place: null })).toBe(false);
  });
});

describe("saving a trip as a plan", () => {
  it("makes a multi-day draft with each step on its own day", () => {
    const draft = itineraryToDraft(trip(4), 1500, "mi");

    expect(draft.name).toBe("4 days in Austin");
    expect([draft.date, draft.endDate, draft.time]).toEqual(["2026-12-12", "2026-12-15", "08:00"]);
    expect([draft.people, draft.budget, draft.area]).toEqual([4, "1500", "Austin, Texas"]);
    expect(draft.notes).toContain("Not a booking");
    expect(draft.notes).toContain("Stay: Fairmont Austin.");

    // Free time isn't a step; the first day's steps carry no day, later ones their own date.
    expect(draft.items.some((i) => i.title === "Free time")).toBe(false);
    expect(draft.items[0]).toMatchObject({ kind: "custom", title: "Drive to Austin", time: "08:00", end: "11:05", day: null, duration: 185, place: null });
    const lunch2 = draft.items.find((i) => i.place?.name === "Lunch 2")!;
    expect(lunch2).toMatchObject({ kind: "restaurant", day: "2026-12-13", time: "12:30", end: "13:30", place: { placeId: "ChIJlunch2xxxxx", kind: "restaurant" } });
    expect(lunch2.notes).toContain("12 min walk");
    expect(lunch2.notes).toContain("Opening hours aren't published");
    expect(draft.items.find((i) => i.place?.name === "Sight 3")).toMatchObject({ kind: "activity", day: "2026-12-14" });
    expect(draft.items.at(-1)).toMatchObject({ title: "Drive home to Dallas", day: "2026-12-15" });

    // The stay is named, not linked as a restaurant or activity; no step gets an invented cost.
    expect(draft.items.find((i) => i.title === "Check in at Fairmont Austin")).toMatchObject({ kind: "custom", place: null });
    expect(draft.items.every((i) => i.cost === null)).toBe(true);
  });

  it("a day trip has no end date, and a long trip fits the plan's limit and says what was left out", () => {
    const dayTrip = itineraryToDraft(trip(1), 0, "mi");
    expect([dayTrip.name, dayTrip.endDate, dayTrip.budget]).toEqual(["Day trip to Austin", "", ""]);

    const long = itineraryToDraft(trip(12), 3000, "mi");
    expect(long.items.length).toBeLessThanOrEqual(MaxItems);
    expect(long.items.some((i) => i.title === "Breakfast")).toBe(false);
    expect(long.notes).toMatch(/\d+ steps were left out/);
    expect(long.items[0].title).toBe("Drive to Austin");
  });
});
