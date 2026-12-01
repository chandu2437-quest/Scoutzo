import { describe, expect, it } from "vitest";
import {
  anchorOf,
  appendPage,
  conflicts,
  picksToDraft,
  radiusStops,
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

const start: WorkspaceState = { picks: [], explore: { mode: "city", label: "Dallas" }, exploreAt: 0, revision: 0, scopes: {} };
const downtown = { latitude: 32.7767, longitude: -96.797 };
const fortWorth = { latitude: 32.7555, longitude: -97.3308 };

function pick(section: SectionSpec, id: string, point: Pick["point"], now: number) {
  return { type: "toggle" as const, now, pick: { sectionId: section.id, id, title: id, kind: section.stepKind, stepLabel: section.stepLabel, point, image: null } };
}

describe("connected selections (spec V3 §7, acceptance B and C)", () => {
  it("picking a cinema re-centres food on it, but not the cinemas themselves", () => {
    const s = workspaceReducer(start, pick(cinemas, "AMC", downtown, 1));
    expect(searchPointFor(food, s.picks, s.explore)).toEqual({ point: downtown, area: null, near: "AMC", radiusKm: null });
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
    expect(searchPointFor(cinemas, s.picks, s.explore, s.exploreAt)).toEqual({ point: null, area: "Uptown", near: "Uptown", radiusKm: null });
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

describe("a section's own scope and radius (spec V3 §7)", () => {
  const anchored = workspaceReducer(start, pick(cinemas, "AMC", downtown, 1));
  const scoped = (s: WorkspaceState, section: SectionSpec) => searchPointFor(section, s.picks, s.explore, s.exploreAt, s.scopes[section.id]);

  it("one section can ignore the picks or look in its own area; the others still follow the anchor", () => {
    let s = workspaceReducer(anchored, { type: "scope", sectionId: "food", scope: { where: "explore", area: null, radiusKm: null } });
    expect(scoped(s, food)).toEqual({ point: null, area: null, near: "Dallas", radiusKm: null });
    expect(s.picks).toBe(anchored.picks); // nothing picked is touched
    expect(s.revision).toBe(anchored.revision);

    s = workspaceReducer(s, { type: "scope", sectionId: "food", scope: { where: "area", area: "Bishop Arts", radiusKm: 8 } });
    // A typed area is searched by name: no centre, so no radius is sent.
    expect(scoped(s, food)).toEqual({ point: null, area: "Bishop Arts", near: "Bishop Arts", radiusKm: null });
    const music: SectionSpec = { ...food, id: "music" };
    expect(scoped(s, music).near).toBe("AMC");
  });

  it("a radius limits the section's search and changes only that section's key", () => {
    const s = workspaceReducer(anchored, { type: "scope", sectionId: "food", scope: { where: "auto", area: null, radiusKm: 8 } });
    expect(scoped(s, food)).toEqual({ point: downtown, area: null, near: "AMC", radiusKm: 8 });
    expect(searchKey(food, s.picks, s.explore, 0, s.scopes.food)).not.toBe(searchKey(food, anchored.picks, anchored.explore));
    expect(searchKey(cinemas, s.picks, s.explore, 0, s.scopes.cinemas)).toBe(searchKey(cinemas, anchored.picks, anchored.explore));
  });

  it("back to the default forgets the section's scope; an empty area isn't a scope", () => {
    let s = workspaceReducer(anchored, { type: "scope", sectionId: "food", scope: { where: "auto", area: null, radiusKm: 8 } });
    s = workspaceReducer(s, { type: "scope", sectionId: "food", scope: { where: "auto", area: null, radiusKm: null } });
    expect(s.scopes).toEqual({});
    s = workspaceReducer(s, { type: "scope", sectionId: "food", scope: { where: "area", area: "  ", radiusKm: 8 } });
    expect(s.scopes.food).toEqual({ where: "auto", area: null, radiusKm: 8 });
  });

  it("the slider stops are in miles in the US and km in India, within what the API accepts", () => {
    expect(radiusStops("miles").map((x) => x.label)).toEqual(["1 mi", "2 mi", "5 mi", "10 mi", "25 mi"]);
    expect(radiusStops("miles")[2].km).toBe(8);
    expect(radiusStops("km").map((x) => x.km)).toEqual([2, 5, 10, 25, 40]);
    for (const stop of [...radiusStops("miles"), ...radiusStops("km")]) {
      expect(stop.km).toBeGreaterThanOrEqual(1);
      expect(stop.km).toBeLessThanOrEqual(50);
    }
  });

  it("a further page never shows a place twice", () => {
    const id = (x: { id: string }) => x.id;
    expect(appendPage([{ id: "a" }, { id: "b" }], [{ id: "b" }, { id: "c" }, { id: "c" }], id).map(id)).toEqual(["a", "b", "c"]);
  });
});
