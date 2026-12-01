/**
 * Trip discovery (spec V3 §4–5): the traveller's preferences, the budget arithmetic and the URL form of both. Pure
 * functions, shared by the page and its tests.
 *
 * The budget is kept as **one canonical group total**. "Per person" is only a way of showing and typing it, so
 * switching between the two never changes the money, and changing the party size keeps the total.
 */
export type TripMode = "any" | "drive" | "fly" | "train";
export type BudgetBasis = "group" | "perPerson";
export type TripSort = "best" | "travelTime" | "cost";

export type TripLimits = {
  currency: string;
  budgetMin: number;
  budgetMax: number;
  budgetStep: number;
  budgetDefault: number;
  defaultDays: number;
  defaultPeople: number;
  styles: string[];
};

export type TripPrefs = {
  /** The starting city, by name. */
  from: string;
  /** A destination slug, or null for "Anywhere". */
  to: string | null;
  days: number;
  people: number;
  mode: TripMode;
  /** The whole group's budget, in the country's currency. */
  budget: number;
  basis: BudgetBasis;
  styles: string[];
  sort: TripSort;
  /** One-way driving limit in hours; null = the default for the trip's length. */
  maxHours: number | null;
  /** ISO date the trip starts, for the season; null = this month. */
  start: string | null;
  /** "HH:MM" to set off on the first day; null = 8 am. Shapes a drive only. */
  leave: string | null;
  /** "HH:MM" to be home by on the last day; null = no limit. Shapes a drive only. */
  back: string | null;
};

export const maxDays = 14;
export const maxPeople = 20;
const modes: TripMode[] = ["any", "drive", "fly", "train"];
const sorts: TripSort[] = ["best", "travelTime", "cost"];

export function defaultPrefs(limits: TripLimits, from: string): TripPrefs {
  return {
    from,
    to: null,
    days: limits.defaultDays,
    people: limits.defaultPeople,
    mode: "any",
    budget: limits.budgetDefault,
    basis: "group",
    styles: [],
    sort: "best",
    maxHours: null,
    start: null,
    leave: null,
    back: null,
  };
}

/** A typed time the plan can use: leaving 03:00–20:00, home by 06:00 or later (the API's limits). */
export function tripTime(value: string | null | undefined, kind: "leave" | "back"): string | null {
  if (!value || !/^([01]\d|2[0-3]):[0-5]\d$/.test(value)) return null;
  return kind === "leave" ? (value >= "03:00" && value <= "20:00" ? value : null) : value >= "06:00" ? value : null;
}

const int = (value: string | undefined, min: number, max: number): number | null => {
  if (!value || !/^\d{1,9}$/.test(value)) return null;
  const n = Number(value);
  return n >= min && n <= max ? n : null;
};

type Params = Record<string, string | string[] | undefined>;
const one = (v: string | string[] | undefined) => (Array.isArray(v) ? v[0] : v);

/** Preferences from the URL; anything missing or invalid falls back to the default rather than an error. */
export function parseTripParams(params: Params, limits: TripLimits, from: string): TripPrefs {
  const d = defaultPrefs(limits, from);
  const mode = one(params.mode) as TripMode;
  const sort = one(params.sort) as TripSort;
  const to = one(params.to);
  const start = one(params.start);
  const hours = Number(one(params.max));
  return {
    from: one(params.from)?.trim().slice(0, 80) || d.from,
    to: to && /^[a-z0-9-]{1,80}$/.test(to) ? to : null,
    days: int(one(params.days), 1, maxDays) ?? d.days,
    people: int(one(params.people), 1, maxPeople) ?? d.people,
    mode: modes.includes(mode) ? mode : d.mode,
    budget: int(one(params.budget), 1, 100_000_000) ?? d.budget,
    basis: one(params.per) === "person" ? "perPerson" : "group",
    styles: (one(params.styles) ?? "").split(",").filter((s) => limits.styles.includes(s)),
    sort: sorts.includes(sort) ? sort : d.sort,
    maxHours: Number.isFinite(hours) && hours >= 0.5 && hours <= 24 ? hours : null,
    start: start && /^\d{4}-\d{2}-\d{2}$/.test(start) ? start : null,
    leave: tripTime(one(params.leave), "leave"),
    back: tripTime(one(params.back), "back"),
  };
}

/** The query string for these preferences: only what differs from the defaults, so plain links stay short. */
export function tripSearch(prefs: TripPrefs, limits: TripLimits, defaultFrom: string): string {
  const d = defaultPrefs(limits, defaultFrom);
  const q = new URLSearchParams();
  if (prefs.from && prefs.from !== d.from) q.set("from", prefs.from);
  if (prefs.to) q.set("to", prefs.to);
  if (prefs.days !== d.days) q.set("days", String(prefs.days));
  if (prefs.people !== d.people) q.set("people", String(prefs.people));
  if (prefs.mode !== d.mode) q.set("mode", prefs.mode);
  if (prefs.budget !== d.budget) q.set("budget", String(prefs.budget));
  if (prefs.basis === "perPerson") q.set("per", "person");
  if (prefs.styles.length > 0) q.set("styles", prefs.styles.join(","));
  if (prefs.sort !== d.sort) q.set("sort", prefs.sort);
  if (prefs.maxHours !== null) q.set("max", String(prefs.maxHours));
  if (prefs.start) q.set("start", prefs.start);
  if (prefs.leave) q.set("leave", prefs.leave);
  if (prefs.back) q.set("back", prefs.back);
  return q.toString();
}

/** The budget as shown and typed: the group total, or each person's share of it (to the cent). */
export function shownBudget(prefs: Pick<TripPrefs, "budget" | "basis" | "people">): number {
  return prefs.basis === "group" ? prefs.budget : Math.round((prefs.budget / prefs.people) * 100) / 100;
}

/** The other way of reading the same money (per person when showing the group total, and the reverse). */
export function otherBudget(prefs: Pick<TripPrefs, "budget" | "basis" | "people">): number {
  return shownBudget({ ...prefs, basis: prefs.basis === "group" ? "perPerson" : "group" });
}

/** A typed amount (in the shown basis) as the canonical group total. Null when it isn't a positive amount. */
export function budgetFromInput(text: string, basis: BudgetBasis, people: number): number | null {
  const cleaned = text.replace(/[^\d.]/g, "");
  if (!cleaned || !/^\d+(\.\d{0,2})?$/.test(cleaned)) return null;
  const total = Math.round(Number(cleaned) * (basis === "group" ? 1 : people));
  return total >= 1 && total <= 100_000_000 ? total : null;
}

/** Where the slider's thumb sits for a total: clamped to its range (a typed amount may lie outside it). */
export function sliderPosition(total: number, limits: Pick<TripLimits, "budgetMin" | "budgetMax">): number {
  return Math.min(limits.budgetMax, Math.max(limits.budgetMin, total));
}

const locales: Record<string, string> = { INR: "en-IN", USD: "en-US" };

/** Whole-unit money in the currency's own format ("$1,500", "₹1,50,000"). Never converts between currencies. */
export function formatMoney(amount: number, currency: string): string {
  return new Intl.NumberFormat(locales[currency] ?? "en-US", { style: "currency", currency, maximumFractionDigits: 0 }).format(amount);
}

/** Straight-line distance in the country's unit, rounded to the nearest 5 beyond 50. */
export function formatDistance(km: number, unit: string): string {
  const value = unit === "mi" ? km / 1.609344 : km;
  const rounded = value >= 50 ? Math.round(value / 5) * 5 : Math.round(value);
  return `${rounded.toLocaleString("en-US")} ${unit}`;
}

/**
 * Guards against stale answers: each request takes a ticket, and only the newest ticket's answer may be shown, so a
 * slow earlier search can never overwrite a newer one (acceptance test D).
 */
export function latestOnly() {
  let current = 0;
  return {
    next: () => ++current,
    isLatest: (ticket: number) => ticket === current,
  };
}

/** A widening suggestion from the API, applied to the preferences. Unknown fields change nothing. */
export function applyWiden(prefs: TripPrefs, field: string, value: string): TripPrefs {
  const n = Number(value);
  switch (field) {
    case "styles":
      return { ...prefs, styles: [] };
    case "days":
      return Number.isInteger(n) && n >= 1 && n <= maxDays ? { ...prefs, days: n } : prefs;
    case "maxTravelHours":
      return n >= 0.5 && n <= 24 ? { ...prefs, maxHours: n } : prefs;
    case "mode":
      return modes.includes(value as TripMode) ? { ...prefs, mode: value as TripMode } : prefs;
    case "budget":
      return n > 0 ? { ...prefs, budget: Math.round(prefs.basis === "group" ? n : n * prefs.people) } : prefs;
    default:
      return prefs;
  }
}
