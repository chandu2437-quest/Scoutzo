import { describe, expect, it } from "vitest";
import {
  anchorOf,
  conflicts,
  picksToDraft,
  readSavedPicks,
  searchKey,
  searchPointFor,
  workspaceReducer,
  type Pick,
  type SectionSpec,
  type WorkspaceState,
} from "../workspace";

const cinemas: SectionSpec = { id: "cinemas", title: "Cinemas", kind: "places", category: "activities", activityKind: "movies", stepKind: "activity", stepLabel: "Cinema" };
const food: SectionSpec = { id: "food", title: "Food", kind: "places", category: "restaurants", stepKind: "restaurant", stepLabel: "Food" };

const start: WorkspaceState = { picks: [], explore: { mode: "city", label: "Dallas" }, exploreAt: 0, revision: 0 };
const downtown = { latitude: 32.7767, longitude: -96.797 };
const fortWorth = { latitude: 32.7555, longitude: -97.3308 };

function pick(section: SectionSpec, id: string, point: Pick["point"], now: number) {
  return { type: "toggle" as const, now, pick: { sectionId: section.id, id, title: id, kind: section.stepKind, stepLabel: section.stepLabel, point, image: null } };
}

describe("connected selections (spec V3 §7, acceptance B and C)", () => {
  it("picking a cinema re-centres food on it, but not the cinemas themselves", () => {
    const s = workspaceReducer(start, pick(cinemas, "AMC", downtown, 1));
    expect(searchPointFor(food, s.picks, s.explore)).toEqual({ point: downtown, area: null, near: "AMC" });
    expect(searchPointFor(cinemas, s.picks, s.explore).near).toBe("Dallas");
    expect(searchKey(cinemas, s.picks, s.explore)).toBe(searchKey(cinemas, start.picks, start.explore));
    expect(s.revision).toBe(1);
  });

  it("food first works the same way round: a restaurant anchors the cinema search", () => {
    const s = workspaceReducer(start, pick(food, "Tacos", downtown, 1));
    expect(searchPointFor(cinemas, s.picks, s.explore).near).toBe("Tacos");
  });

  it("the newest place pick is the anchor; a film is never one", () => {
    let s = workspaceReducer(start, pick(cinemas, "AMC", downtown, 1));
    s = workspaceReducer(s, { type: "toggle", now: 2, pick: { sectionId: "now", id: "film", title: "Film", kind: "movie", stepLabel: "Film", point: null, image: null } });
    expect(anchorOf(s.picks)?.id).toBe("AMC");
    s = workspaceReducer(s, pick(food, "Tacos", fortWorth, 3));
    expect(anchorOf(s.picks)?.id).toBe("Tacos");
  });

  it("a locked pick is never replaced or removed, and gets a distance warning instead", () => {
    let s = workspaceReducer(start, pick(cinemas, "AMC", downtown, 1));
    s = workspaceReducer(s, { type: "lock", id: "AMC" });
    expect(workspaceReducer(s, pick(cinemas, "Other", downtown, 2)).picks.map((p) => p.id)).toEqual(["AMC"]);
    expect(workspaceReducer(s, { type: "remove", id: "AMC" }).picks).toHaveLength(1);
    s = workspaceReducer(s, pick(food, "Far", fortWorth, 3));
    const found = conflicts(s.picks, "miles");
    expect(found).toHaveLength(1);
    expect(found[0].id).toBe("AMC");
    expect(found[0].reason).toMatch(/^\d+(\.\d)? mi from Far \(straight line\)$/);
  });

  it("changing the explore area doesn't touch picks and searches the typed area", () => {
    let s = workspaceReducer(start, pick(food, "Tacos", downtown, 1));
    s = workspaceReducer(s, { type: "explore", explore: { mode: "area", label: "Uptown" }, now: 2 });
    expect(s.picks).toHaveLength(1);
    // The newer intent wins: every section browses Uptown until the next pick, which centres them again.
    expect(searchPointFor(cinemas, s.picks, s.explore, s.exploreAt)).toEqual({ point: null, area: "Uptown", near: "Uptown" });
    s = workspaceReducer(s, pick(cinemas, "AMC", downtown, 3));
    expect(searchPointFor(food, s.picks, s.explore, s.exploreAt).near).toBe("AMC");
  });
});

describe("plan handoff", () => {
  it("turns picks into Plan Builder steps with place ids and the film's catalog id, costs unknown", () => {
    let s = workspaceReducer(start, pick(cinemas, "ChIJcinema123", downtown, 1));
    s = workspaceReducer(s, { type: "toggle", now: 2, pick: { sectionId: "now", id: "00000000-0000-0000-0000-000000000001", title: "Film", kind: "movie", stepLabel: "Film", point: null, image: null } });
    const draft = picksToDraft("Movie Night", s.picks, "Dallas", 2, "2026-11-25");
    expect(draft.items.map((i) => [i.kind, i.place?.placeId ?? null, i.refId, i.cost])).toEqual([
      ["activity", "ChIJcinema123", null, null],
      ["movie", null, "00000000-0000-0000-0000-000000000001", null],
    ]);
    expect(draft.date).toBe("2026-11-25");
  });

  it("saved picks expire after a day and bad data is ignored", () => {
    const picks = [{ sectionId: "food", id: "x", title: "X" }];
    expect(readSavedPicks(JSON.stringify({ savedAt: 0, picks }), 1000)).toHaveLength(1);
    expect(readSavedPicks(JSON.stringify({ savedAt: 0, picks }), 25 * 3600 * 1000)).toHaveLength(0);
    expect(readSavedPicks("not json", 0)).toEqual([]);
  });
});
