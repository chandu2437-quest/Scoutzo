import type { SectionSpec } from "./workspace";

/**
 * What each occasion opens straight onto (spec V3 §3): its sections, in order. Places sections search around the anchor;
 * films sections list real titles. Occasions without an entry (trips, surprise me) keep their own page.
 */
export const workspaceSections: Record<string, SectionSpec[]> = {
  "movie-night": [
    { id: "now", title: "In cinemas near you", kind: "films", stepKind: "movie", stepLabel: "Film", hint: "Showing now" },
    { id: "cinemas", title: "Cinemas", kind: "places", category: "activities", activityKind: "movies", stepKind: "activity", stepLabel: "Cinema" },
    { id: "food", title: "Food before or after", kind: "places", category: "restaurants", stepKind: "restaurant", stepLabel: "Food" },
    { id: "stream", title: "Or stream at home", kind: "films", stepKind: "movie", stepLabel: "Film at home", hint: "Popular in your language" },
  ],
  tonight: [
    { id: "food", title: "Food", kind: "places", category: "restaurants", stepKind: "restaurant", stepLabel: "Food" },
    { id: "fun", title: "Things to do", kind: "places", category: "activities", activityKind: null, stepKind: "activity", stepLabel: "Activity" },
    { id: "cinemas", title: "Cinemas", kind: "places", category: "activities", activityKind: "movies", stepKind: "activity", stepLabel: "Cinema" },
  ],
  "date-night": [
    { id: "dining", title: "Dining", kind: "places", category: "restaurants", query: "romantic restaurant", stepKind: "restaurant", stepLabel: "Dinner" },
    { id: "fun", title: "Something to do", kind: "places", category: "activities", activityKind: null, stepKind: "activity", stepLabel: "Activity" },
    { id: "music", title: "Live music", kind: "places", category: "activities", activityKind: "music", stepKind: "activity", stepLabel: "Music" },
  ],
  weekend: [
    { id: "outdoors", title: "Outdoors", kind: "places", category: "activities", activityKind: "outdoors", stepKind: "activity", stepLabel: "Outdoors" },
    { id: "food", title: "Brunch and food", kind: "places", category: "restaurants", query: "brunch", stepKind: "restaurant", stepLabel: "Food" },
    { id: "culture", title: "Museums and galleries", kind: "places", category: "activities", activityKind: "culture", stepKind: "activity", stepLabel: "Culture" },
    { id: "games", title: "Games and bowling", kind: "places", category: "activities", activityKind: "games", stepKind: "activity", stepLabel: "Games" },
  ],
  "stay-in": [
    { id: "stream", title: "Something to watch", kind: "films", stepKind: "movie", stepLabel: "Film", hint: "Popular in your language" },
    { id: "food", title: "Food to pick up", kind: "places", category: "restaurants", query: "takeout", stepKind: "restaurant", stepLabel: "Food" },
  ],
};
