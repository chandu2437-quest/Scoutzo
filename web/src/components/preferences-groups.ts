import type { PreferenceChoices, Preferences } from "@/lib/api/preferences";
import type { PreferenceGroup } from "./preferences-form";

type Provider = { id: string; name: string; accessTypes: string[] };

/**
 * One chip per streaming service the feed lists in the country (subscription, free or with ads). A chip's value is the
 * service's provider ids joined by commas: the service itself plus its plans and store copies ("Netflix Standard with Ads",
 * "HBO Max Amazon Channel"), so having "Netflix" counts whichever of them a film is on.
 */
export function serviceChoices(providers: Provider[]): { code: string; name: string }[] {
  const streaming = providers.filter((p) => p.accessTypes.some((a) => a === "subscription" || a === "free" || a === "ads"));
  const isVariantOf = (p: Provider, base: Provider) => p.id !== base.id && p.name.toLowerCase().startsWith(`${base.name.toLowerCase()} `);
  const bases = streaming.filter((p) => !/\bchannel\b/i.test(p.name) && !streaming.some((other) => isVariantOf(p, other)));
  return bases
    .map((b) => ({ code: [b.id, ...streaming.filter((p) => isVariantOf(p, b)).map((p) => p.id)].join(","), name: b.name }))
    .sort((a, b) => a.name.localeCompare(b.name, "en", { sensitivity: "base" }));
}

/** The form's groups, in the order people think about them: going out, food, then movies. */
export function preferenceGroups(choices: PreferenceChoices, saved: Preferences | null, providers: Provider[] = []): PreferenceGroup[] {
  const services = serviceChoices(providers);
  const savedServices = new Set(saved?.streamingServices ?? []);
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
    ...(services.length > 0
      ? [
          {
            name: "streamingServices" as const,
            title: "Streaming services you have",
            description: "A night in leads with films on these.",
            choices: services,
            selected: services.filter((s) => s.code.split(",").some((id) => savedServices.has(id))).map((s) => s.code),
            max: 10,
          },
        ]
      : []),
  ];
}
