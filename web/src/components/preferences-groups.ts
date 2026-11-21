import type { PreferenceChoices, Preferences } from "@/lib/api/preferences";
import type { PreferenceGroup } from "./preferences-form";

/** The form's groups, in the order people think about them: going out, food, then movies. */
export function preferenceGroups(choices: PreferenceChoices, saved: Preferences | null): PreferenceGroup[] {
  return [
    {
      name: "interests",
      title: "Places and things you enjoy",
      description: "We'll put ideas like these first when you pick an occasion.",
      choices: choices.interests,
      selected: saved?.interests ?? [],
      max: choices.limits.interests,
    },
    {
      name: "cuisines",
      title: "Cuisines you love",
      description: "For food ideas like dinner out, brunch or snacks.",
      choices: choices.cuisines,
      selected: saved?.cuisines ?? [],
      max: choices.limits.cuisines,
    },
    {
      name: "movieGenres",
      title: "Movies and shows you like",
      description: "Genres you reach for on a movie night.",
      choices: choices.movieGenres,
      selected: saved?.movieGenres ?? [],
      max: choices.limits.movieGenres,
    },
    {
      name: "movieLanguages",
      title: "Languages you watch in",
      description: "We'll show titles in these languages first.",
      choices: choices.movieLanguages,
      selected: saved?.movieLanguages ?? [],
      max: choices.movieLanguages.length,
    },
  ];
}
