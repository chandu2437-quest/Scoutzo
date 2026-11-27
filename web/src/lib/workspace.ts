/**
 * Occasion workspaces (spec V3 §3, §7): sections of real results (films, cinemas, food, things to do) where picking
 * something in one section re-centres the others on it. Pure functions, shared by the page and its tests.
 *
 * - The **explore location** is where browsing starts (the viewer's city, "near me" for this visit, or an area typed in
 *   the workspace). It never changes the saved location.
 * - The **anchor** is the most recent pick that has a place (a cinema, a restaurant). A film alone is not a place.
 * - Picking or dropping an anchor refreshes only the other place sections; picks are kept (a far one gets a warning, a
 *   locked one is never removed).
 */
import { emptyDraft, newKey, type BuilderDraft, type BuilderItem } from "./plan-builder";

export type SectionKind = "films" | "places";

/** One section of a workspace. `places` sections search the places provider around the anchor (or explore location). */
export type SectionSpec = {
  id: string;
  title: string;
  kind: SectionKind;
  /** places: the provider search (restaurants, or activities of one kind). */
  category?: "restaurants" | "activities";
  activityKind?: string | null;
  /** places: a text search instead of a kind ("romantic restaurant"). */
  query?: string | null;
  /** How the step is stored in a plan. */
  stepKind: "restaurant" | "activity" | "movie";
  /** Short label for the step in the plan ("Dinner", "Film"). */
  stepLabel: string;
  /** The honest caption under the heading, e.g. "Restaurants near your cinema". */
  hint?: string;
};

export type Point = { latitude: number; longitude: number };

/** What was picked. Places carry their provider id and point; films their catalog id. */
export type Pick = {
  sectionId: string;
  id: string;
  title: string;
  kind: SectionSpec["stepKind"];
  stepLabel: string;
  point: Point | null;
  /** Google photo name or TMDB poster path, for the summary. */
  image: { type: "poster" | "place"; value: string } | null;
  locked: boolean;
  /** When it was picked (orders the anchor and the plan). */
  at: number;
};

export type Explore =
  | { mode: "city"; label: string }
  | { mode: "me"; label: string; point: Point }
  | { mode: "area"; label: string };

/** `exploreAt`: when the explore location was last chosen; picks made before it no longer centre the other sections. */
export type WorkspaceState = { picks: Pick[]; explore: Explore; exploreAt: number; revision: number };

export type WorkspaceAction =
  | { type: "toggle"; pick: Omit<Pick, "locked" | "at">; now: number }
  | { type: "lock"; id: string }
  | { type: "remove"; id: string }
  | { type: "explore"; explore: Explore; now: number }
  | { type: "restore"; picks: Pick[] };

/** One pick per section: picking another place in the same section replaces it, unless that pick is locked. */
export function workspaceReducer(state: WorkspaceState, action: WorkspaceAction): WorkspaceState {
  switch (action.type) {
    case "toggle": {
      const existing = state.picks.find((p) => p.id === action.pick.id && p.sectionId === action.pick.sectionId);
      if (existing) {
        return existing.locked ? state : bump({ ...state, picks: state.picks.filter((p) => p !== existing) });
      }
      const sameSection = state.picks.find((p) => p.sectionId === action.pick.sectionId);
      if (sameSection?.locked) return state;
      const picks = state.picks.filter((p) => p !== sameSection).concat({ ...action.pick, locked: false, at: action.now });
      return bump({ ...state, picks });
    }
    case "lock":
      return { ...state, picks: state.picks.map((p) => (p.id === action.id ? { ...p, locked: !p.locked } : p)) };
    case "remove": {
      const pick = state.picks.find((p) => p.id === action.id);
      return !pick || pick.locked ? state : bump({ ...state, picks: state.picks.filter((p) => p !== pick) });
    }
    case "explore":
      return bump({ ...state, explore: action.explore, exploreAt: action.now });
    case "restore":
      return bump({ ...state, picks: action.picks });
  }
}

/** Every change that can move the anchor gets a new revision; answers for an older revision are thrown away. */
function bump(state: WorkspaceState): WorkspaceState {
  return { ...state, revision: state.revision + 1 };
}

/**
 * The newest pick with a place, if any. With `since`, only picks made after it count: choosing another area to explore is
 * the newer intent, so it re-centres every section until the next pick.
 */
export function anchorOf(picks: Pick[], since = 0): Pick | null {
  return picks.filter((p) => p.point && p.at > since).sort((a, b) => b.at - a.at)[0] ?? null;
}

/**
 * Where a section searches: around the anchor unless the anchor is in this section (then the explore location, so the
 * section can still offer alternatives to its own pick).
 */
export function searchPointFor(
  section: SectionSpec,
  picks: Pick[],
  explore: Explore,
  since = 0,
): { point: Point | null; area: string | null; near: string } {
  const anchor = anchorOf(picks, since);
  if (anchor && anchor.sectionId !== section.id) return { point: anchor.point, area: null, near: anchor.title };
  if (explore.mode === "me") return { point: explore.point, area: null, near: "you" };
  if (explore.mode === "area") return { point: null, area: explore.label, near: explore.label };
  return { point: null, area: null, near: explore.label };
}

/** The key a section's results are cached and refreshed by: it changes only when that section's search point changes. */
export function searchKey(section: SectionSpec, picks: Pick[], explore: Explore, since = 0): string {
  const s = searchPointFor(section, picks, explore, since);
  const at = s.point ? `${s.point.latitude.toFixed(3)},${s.point.longitude.toFixed(3)}` : `area:${s.area ?? explore.label}`;
  return `${section.category}|${section.activityKind ?? ""}|${section.query ?? ""}|${at}`;
}

/** Straight-line distance in meters (not road distance; labelled as such where shown). */
export function metersBetween(a: Point, b: Point): number {
  const r = 6371000;
  const rad = (d: number) => (d * Math.PI) / 180;
  const dLat = rad(b.latitude - a.latitude);
  const dLng = rad(b.longitude - a.longitude);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(a.latitude)) * Math.cos(rad(b.latitude)) * Math.sin(dLng / 2) ** 2;
  return 2 * r * Math.asin(Math.sqrt(h));
}

/** Picks farther than this (straight line) from the anchor get a warning. */
export const FarMeters = 8000;

export type Conflict = { id: string; reason: string };

/** Picks that are far from the anchor: kept, with the reason, and a Replace option unless locked. */
export function conflicts(picks: Pick[], unit: "miles" | "km"): Conflict[] {
  const anchor = anchorOf(picks);
  if (!anchor?.point) return [];
  return picks
    .filter((p) => p !== anchor && p.point)
    .map((p) => ({ p, m: metersBetween(p.point!, anchor.point!) }))
    .filter((x) => x.m > FarMeters)
    .map((x) => ({ id: x.p.id, reason: `${distanceText(x.m, unit)} from ${anchor.title} (straight line)` }));
}

export function distanceText(meters: number, unit: "miles" | "km"): string {
  if (unit === "miles") {
    const miles = meters / 1609.344;
    return `${miles < 10 ? miles.toFixed(1) : Math.round(miles)} mi`;
  }
  return meters < 1000 ? `${Math.round(meters / 10) * 10} m` : `${(meters / 1000).toFixed(meters < 10000 ? 1 : 0)} km`;
}

/** The picks as a Plan Builder draft (no times: the builder or the showtimes set them). Costs stay unknown. */
export function picksToDraft(name: string, picks: Pick[], area: string, people: number, date: string): BuilderDraft {
  const order: Record<Pick["kind"], number> = { restaurant: 0, activity: 1, movie: 1 };
  const items: BuilderItem[] = [...picks]
    .sort((a, b) => order[a.kind] - order[b.kind] || a.at - b.at)
    .map((p) => ({
      key: newKey(),
      id: null,
      kind: p.kind,
      title: p.kind === "movie" ? p.title : `${p.stepLabel}: ${p.title}`,
      time: null,
      end: null,
      day: null,
      place: p.point && p.kind !== "movie" ? { placeId: p.id, name: p.title, kind: p.kind } : null,
      refId: p.kind === "movie" && !p.point ? p.id : null,
      image: p.image,
      cost: null,
      costBasis: "perPerson",
      quantity: null,
      duration: null,
      notes: "",
    }));
  return { ...emptyDraft(), name, date, people, area, items };
}

/** Saved picks for one workspace on this device (guest or not), for a day. */
export const picksStorageKey = (occasion: string) => `scoutzo-workspace-${occasion}`;
export const PicksTtlMs = 24 * 60 * 60 * 1000;

export function readSavedPicks(raw: string | null, now: number): Pick[] {
  if (!raw) return [];
  try {
    const parsed = JSON.parse(raw) as { savedAt?: number; picks?: Pick[] };
    if (typeof parsed.savedAt !== "number" || now - parsed.savedAt > PicksTtlMs || !Array.isArray(parsed.picks)) return [];
    return parsed.picks.filter((p) => typeof p?.id === "string" && typeof p?.sectionId === "string" && typeof p?.title === "string");
  } catch {
    return [];
  }
}
