import { describe, expect, it } from "vitest";
import {
  applyWiden,
  budgetFromInput,
  defaultPrefs,
  formatDistance,
  formatMoney,
  latestOnly,
  otherBudget,
  parseTripParams,
  shownBudget,
  sliderPosition,
  tripSearch,
  type TripLimits,
} from "../trips";

const usd: TripLimits = { currency: "USD", budgetMin: 200, budgetMax: 10000, budgetStep: 100, budgetDefault: 1500, defaultDays: 3, defaultPeople: 2, styles: ["beach", "nature", "city"] };

describe("budget (acceptance test D)", () => {
  it("keeps one group total when switching between group and per person", () => {
    const prefs = { ...defaultPrefs(usd, "Dallas"), people: 4, budget: 1500 };
    expect(shownBudget(prefs)).toBe(1500);
    expect(otherBudget(prefs)).toBe(375);
    const perPerson = { ...prefs, basis: "perPerson" as const };
    expect(perPerson.budget).toBe(1500);
    expect(shownBudget(perPerson)).toBe(375);
    expect(otherBudget(perPerson)).toBe(1500);
  });

  it("keeps the total when the party changes, and shows shares to the cent", () => {
    const prefs = { ...defaultPrefs(usd, "Dallas"), basis: "perPerson" as const, people: 3, budget: 1000 };
    expect(shownBudget(prefs)).toBe(333.33);
    expect(otherBudget(prefs)).toBe(1000);
  });

  it("reads a typed amount in the shown basis, including amounts outside the slider", () => {
    expect(budgetFromInput("$1,500", "group", 4)).toBe(1500);
    expect(budgetFromInput("375", "perPerson", 4)).toBe(1500);
    expect(budgetFromInput("25000", "group", 2)).toBe(25000);
    expect(budgetFromInput("", "group", 2)).toBeNull();
    expect(budgetFromInput("0", "group", 2)).toBeNull();
    expect(budgetFromInput("abc", "group", 2)).toBeNull();
    expect(budgetFromInput("1.2.3", "group", 2)).toBeNull();
  });

  it("pins the slider to its ends for amounts outside the range", () => {
    expect(sliderPosition(25000, usd)).toBe(10000);
    expect(sliderPosition(50, usd)).toBe(200);
    expect(sliderPosition(1500, usd)).toBe(1500);
  });

  it("formats each currency its own way and never converts", () => {
    expect(formatMoney(1500, "USD")).toBe("$1,500");
    expect(formatMoney(150000, "INR")).toBe("₹1,50,000");
  });

  it("only the newest request's answer counts", () => {
    const latest = latestOnly();
    const first = latest.next();
    const second = latest.next();
    expect(latest.isLatest(first)).toBe(false);
    expect(latest.isLatest(second)).toBe(true);
  });
});

describe("trip URL", () => {
  it("round-trips preferences and leaves defaults out", () => {
    const d = defaultPrefs(usd, "Dallas");
    expect(tripSearch(d, usd, "Dallas")).toBe("");
    const prefs = { ...d, to: "new-orleans", days: 4, people: 4, mode: "drive" as const, budget: 2000, basis: "perPerson" as const, styles: ["beach", "city"], sort: "cost" as const, maxHours: 6, start: "2026-12-24" };
    const query = tripSearch(prefs, usd, "Dallas");
    expect(parseTripParams(Object.fromEntries(new URLSearchParams(query)), usd, "Dallas")).toEqual(prefs);
  });

  it("ignores anything invalid instead of failing", () => {
    const prefs = parseTripParams({ days: "99", people: "0", mode: "boat", budget: "-5", styles: "beach,casino", to: "../x", max: "90", start: "soon", sort: "x" }, usd, "Dallas");
    expect(prefs).toEqual({ ...defaultPrefs(usd, "Dallas"), styles: ["beach"] });
  });
});

describe("widening a search", () => {
  it("applies one suggestion at a time and nothing else", () => {
    const prefs = { ...defaultPrefs(usd, "Dallas"), styles: ["beach"], mode: "drive" as const, people: 4, basis: "perPerson" as const };
    expect(applyWiden(prefs, "styles", "")).toEqual({ ...prefs, styles: [] });
    expect(applyWiden(prefs, "days", "4")).toEqual({ ...prefs, days: 4 });
    expect(applyWiden(prefs, "maxTravelHours", "8")).toEqual({ ...prefs, maxHours: 8 });
    expect(applyWiden(prefs, "mode", "any")).toEqual({ ...prefs, mode: "any" });
    // The API's budget suggestion is in the basis the traveller is using.
    expect(applyWiden(prefs, "budget", "500").budget).toBe(2000);
    expect(applyWiden(prefs, "unknown", "1")).toBe(prefs);
  });
});

describe("distance", () => {
  it("uses the country's unit", () => {
    expect(formatDistance(293, "mi")).toBe("180 mi");
    expect(formatDistance(293, "km")).toBe("295 km");
    expect(formatDistance(32, "km")).toBe("32 km");
  });
});
