import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";
import { getVocabularyTerms } from "./catalog";
import { cache } from "react";
import { getCurrentUser, sessionFetch } from "./session";
import { languageName } from "../languages";

export type Preferences = Schemas["PreferencesResponse"];
export type PreferenceOptions = Schemas["PreferenceOptionsResponse"];

export type Choice = { code: string; name: string };

/** Everything the preferences form offers, in display order. Public data, so it is cached. */
export type PreferenceChoices = {
  interests: Choice[];
  cuisines: Choice[];
  movieGenres: Choice[];
  movieLanguages: Choice[];
  limits: { interests: number; cuisines: number; movieGenres: number };
};

export async function getPreferenceChoices(): Promise<PreferenceChoices | null> {
  "use cache";
  cacheLife("hours");
  const [options, genres] = await Promise.all([apiGet<PreferenceOptions>("/api/users/preferences/options"), getVocabularyTerms("genre")]);
  if (!options) return null;
  return {
    interests: options.interests,
    cuisines: options.cuisines,
    movieGenres: genres.map((g) => ({ code: g.code, name: g.displayName })),
    movieLanguages: options.movieLanguages.map((code) => ({ code, name: languageName(code) })),
    limits: { interests: options.maxInterests, cuisines: options.maxCuisines, movieGenres: options.maxMovieGenres },
  };
}

/** The signed-in visitor's preferences (personal: never "use cache"d; shared within one request), or null when signed out. */
export const getMyPreferences = cache(async (): Promise<Preferences | null> => {
  if (!(await getCurrentUser())) return null;
  const result = await sessionFetch<Preferences>("/api/users/me/preferences");
  return result.ok ? result.data : null;
});

/**
 * The viewer's location with their preferred movie languages first (only languages their market offers). The location
 * guess still decides when they haven't picked any.
 */
export async function withPreferredLanguages<T extends { language: string; languageName: string; languages: string[] }>(location: T): Promise<T> {
  const preferred = ((await getMyPreferences())?.movieLanguages ?? []).filter((l) => location.languages.includes(l));
  if (preferred.length === 0) return location;
  const languages = [...preferred, ...location.languages.filter((l) => !preferred.includes(l))];
  return { ...location, language: languages[0], languageName: languageName(languages[0]), languages };
}

/** Genre codes with the viewer's favourites first, keeping the list the same length. */
export async function withPreferredGenres(defaults: readonly string[]): Promise<string[]> {
  const preferred = (await getMyPreferences())?.movieGenres ?? [];
  return [...new Set([...preferred, ...defaults])].slice(0, Math.max(defaults.length, Math.min(preferred.length, defaults.length + 2)));
}
