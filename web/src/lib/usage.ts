/**
 * Anonymous usage events (API: POST /api/analytics/events). Every value is from a fixed list: what happened, on which
 * screen and, for a link out, what kind of link and whose site. Never an address, an id, a search text or a person.
 */
export const usageNames = [
  "idea_planned", "trip_searched", "trip_opened", "plan_started", "plan_saved", "plan_scheduled", "plan_shared", "calendar_added", "outbound_click",
] as const;
export const usageSurfaces = ["home", "occasion", "idea", "title", "movies", "places", "plan", "shared-plan", "builder", "trips"] as const;
export const usageTargets = ["maps", "directions", "website", "booking", "showtimes", "streaming", "hotel", "flight", "car", "reference"] as const;

export type UsageName = (typeof usageNames)[number];
export type UsageSurface = (typeof usageSurfaces)[number];
export type UsageTarget = (typeof usageTargets)[number];
export type UsageEvent = { name: UsageName; surface: UsageSurface; target?: UsageTarget; provider?: string };

/** The screen a page address belongs to; null where usage isn't counted (account pages, sign-in, invitations). */
export function surfaceOf(path: string): UsageSurface | null {
  const [first = "", second = ""] = path.split("/").filter(Boolean);
  switch (first) {
    case "": return "home";
    case "discover": return "occasion";
    case "experiences": return "idea";
    case "title": return "title";
    case "movies": case "browse": case "releases": case "new-and-leaving": return "movies";
    case "restaurants": case "activities": return "places";
    case "trips": return "trips";
    case "p": return "shared-plan";
    case "plans": return second === "new" || path.endsWith("/edit") ? "builder" : "plan";
    default: return null;
  }
}

type Out = { target: UsageTarget; provider?: string };

const hasWord = (text: string, ...words: string[]) => words.some((w) => text.includes(w));

/**
 * What kind of link out an address is, judged from its site alone: the kind and a fixed provider name, never the
 * address itself (a search can hold a place or a date). Null for our own pages and for anything that isn't a web link.
 * `hint` is what the link says about itself (`data-out`), for sites that can't be told apart by name.
 */
export function classifyOutbound(href: string, ownHost: string, hint?: string | null, hintProvider?: string | null): Out | null {
  let url: URL;
  try {
    url = new URL(href, `https://${ownHost}`);
  } catch {
    return null;
  }
  if (url.protocol !== "https:" && url.protocol !== "http:") return null;
  const host = url.hostname.toLowerCase().replace(/^www\./, "");
  if (host === ownHost.toLowerCase().replace(/^www\./, "")) return null;

  if (host === "wa.me" || host.endsWith("whatsapp.com")) return null; // sharing with a friend: not a provider click

  const provider = hintProvider && /^[a-z0-9]+(-[a-z0-9]+)*$/.test(hintProvider) && hintProvider.length <= 40 ? hintProvider : undefined;
  if (hint && (usageTargets as readonly string[]).includes(hint)) return { target: hint as UsageTarget, provider: provider ?? known(host, url.pathname)?.provider };
  return known(host, url.pathname) ?? { target: "website" };
}

function known(host: string, path: string): Out | null {
  const google = host === "google.com" || host.endsWith(".google.com") || host === "maps.app.goo.gl";
  if (google) {
    if (path.startsWith("/travel/flights")) return { target: "flight", provider: "google-flights" };
    if (path.startsWith("/travel")) return { target: "hotel", provider: "google-hotels" };
    if (host.startsWith("maps.") || path.startsWith("/maps") || host === "maps.app.goo.gl") {
      return { target: path.includes("/dir") ? "directions" : "maps", provider: "google-maps" };
    }
    return { target: "website", provider: "google-search" };
  }
  if (hasWord(host, "booking.com")) return { target: "hotel", provider: "booking-com" };
  if (hasWord(host, "kayak.")) return { target: path.includes("/cars") ? "car" : "flight", provider: "kayak" };
  if (hasWord(host, "themoviedb.org")) return { target: "reference", provider: "tmdb" };
  if (hasWord(host, "imdb.com")) return { target: "reference", provider: "imdb" };
  if (hasWord(host, "justwatch.com")) return { target: "streaming", provider: "justwatch" };
  if (hasWord(host, "unsplash.com")) return { target: "reference", provider: "unsplash" };
  return null;
}
