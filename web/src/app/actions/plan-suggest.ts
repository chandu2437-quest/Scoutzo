"use server";

import { browsePlaces } from "@/app/actions/places";
import { getPlaceKinds } from "@/lib/api/discovery";
import { getMyPreferences } from "@/lib/api/preferences";
import { getCurrentUser } from "@/lib/api/session";
import { getViewerLocation } from "@/lib/location";
import { panelMovies } from "./plan-panel";

/** Something the New plan form can suggest: a real place (kept as its id) or a title from our catalog. */
export type Suggestion =
  | {
      type: "place";
      kind: "restaurant" | "activity";
      placeId: string;
      name: string;
      note: string | null;
      photoName: string | null;
    }
  | {
      type: "title";
      id: string;
      name: string;
      note: string | null;
      posterPath: string | null;
    };

export type Suggestions = {
  heading: string;
  reason: string | null;
  items: Suggestion[];
} | null;

const movieWords =
  /\b(movie|movies|film|cinema|theatre|theater|watch|show|series|ott|netflix|prime)\b/i;
const foodWords =
  /\b(food|eat|dinner|lunch|brunch|breakfast|restaurant|restaurants|cafe|café|coffee|tea|bakery|biryani|pizza|burger|dosa|thali|sushi|ramen|noodles|chinese|italian|mexican|thai|korean|south indian|north indian|dessert|ice cream|bar|pub|drinks|buffet|street food|bbq|barbecue|seafood|veg)\b/i;
const activityWords =
  /\b(park|museum|gallery|bowling|karting|go kart|trek|hike|hiking|trail|lake|zoo|spa|yoga|gym|swim|sports|cricket|football|badminton|escape room|arcade|games|board games|paintball|trampoline|amusement|water park|workshop|class|pottery|painting|dance|concert|live music|comedy|karaoke|club|shopping|mall|market|temple|fort|palace|walk|picnic|cycling)\b/i;

/**
 * Suggestions for the New plan form, from what the person has typed so far. Only when the words clearly say food, a movie
 * or something to do (so typing a name costs nothing): restaurants nearby (a cuisine they typed, else their saved favourite
 * cuisine), recent cinema releases and new on streaming in their language, or that kind of activity nearby.
 * The position is the browser's, passed for this search only.
 */
export async function planSuggestions(
  text: string,
  position: { latitude: number; longitude: number } | null,
): Promise<Suggestions> {
  const q = text.replace(/\s+/g, " ").trim().slice(0, 80);
  if (q.length < 3) return null;
  const country = (await getViewerLocation()).country;
  const latitude = position
    ? Math.round(position.latitude * 1000) / 1000
    : null;
  const longitude = position
    ? Math.round(position.longitude * 1000) / 1000
    : null;

  if (movieWords.test(q)) {
    const groups = await panelMovies(null);
    const items = groups
      .flatMap((g) =>
        g.items
          .slice(0, 4)
          .map((i) => ({
            ...i,
            note: `${g.heading === "Recent cinema releases" ? "In cinemas" : "Streaming"} · ${i.note ?? ""}`,
          })),
      )
      .slice(0, 8);
    return {
      heading: "Movies you could pick",
      reason: "Recent in cinemas and new on streaming, your language first",
      items: items.map((i) => ({
        type: "title" as const,
        id: i.id,
        name: i.title,
        note: i.note,
        posterPath: i.posterPath,
      })),
    };
  }

  if (foodWords.test(q)) {
    const kinds = await getPlaceKinds();
    const typed = kinds.cuisines.find((c) =>
      q.toLowerCase().includes(c.name.toLowerCase().split(/[ &]/)[0]),
    );
    const saved =
      !typed && (await getCurrentUser())
        ? ((await getMyPreferences())?.cuisines?.[0] ?? null)
        : null;
    const favourite = saved
      ? kinds.cuisines.find((c) => c.code === saved)
      : undefined;
    const cuisine = typed ?? favourite;
    const result = await browsePlaces({
      category: "restaurants",
      kind: cuisine?.code ?? null,
      area: null,
      latitude,
      longitude,
    });
    return {
      heading: cuisine ? `${cuisine.name} near you` : "Restaurants near you",
      reason: typed
        ? null
        : favourite
          ? `From your favourite cuisine: ${favourite.name}`
          : null,
      items: (result?.places ?? []).slice(0, 6).map((p) => ({
        type: "place" as const,
        kind: "restaurant" as const,
        placeId: p.place.externalId,
        name: p.place.name,
        note: [
          p.place.rating !== null ? `★ ${p.place.rating.toFixed(1)}` : null,
          p.distanceMeters !== null
            ? distance(p.distanceMeters, country)
            : null,
          p.place.category,
        ]
          .filter(Boolean)
          .join(" · "),
        photoName: p.place.photo?.name ?? null,
      })),
    };
  }

  const activity = q.match(activityWords)?.[0];
  if (activity) {
    const result = await browsePlaces({
      category: "activities",
      kind: null,
      query: activity,
      area: null,
      latitude,
      longitude,
    });
    return {
      heading: `${activity[0].toUpperCase()}${activity.slice(1)} near you`,
      reason: null,
      items: (result?.places ?? []).slice(0, 6).map((p) => ({
        type: "place" as const,
        kind: "activity" as const,
        placeId: p.place.externalId,
        name: p.place.name,
        note: [
          p.place.rating !== null ? `★ ${p.place.rating.toFixed(1)}` : null,
          p.distanceMeters !== null
            ? distance(p.distanceMeters, country)
            : null,
          p.place.category,
        ]
          .filter(Boolean)
          .join(" · "),
        photoName: p.place.photo?.name ?? null,
      })),
    };
  }

  return null;
}

function distance(meters: number, country: string): string {
  if (country === "US") {
    const miles = meters / 1609.344;
    return miles < 0.1
      ? `${Math.round((meters * 3.28084) / 10) * 10} ft`
      : `${miles.toFixed(1)} mi`;
  }
  return meters < 1000
    ? `${Math.round(meters / 10) * 10} m`
    : `${(meters / 1000).toFixed(1)} km`;
}
