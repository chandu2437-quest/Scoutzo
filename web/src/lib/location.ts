import "server-only";

import { cookies, headers } from "next/headers";
import { getMarkets, type Market } from "./api/reference";
import { languageName } from "./languages";
import { languageForRegion, locationCookie, type SavedLocation } from "./region-language";

export type ViewerLocation = {
  country: string;
  countryName: string;
  region?: string;
  regionName?: string;
  city?: string;
  /** The language shown first, e.g. "te". */
  language: string;
  languageName: string;
  /** The market's languages in priority order (the viewer's language first). */
  languages: string[];
  /** gps / manual: chosen by the visitor. browser / default: our guess, so we may offer to detect it. */
  source: "gps" | "manual" | "browser" | "default";
  markets: Market[];
};

/**
 * Where the visitor is and which language to show first: their saved choice (cookie), else a guess from
 * the browser's language settings (e.g. "te-IN"), else the first configured market. Request-time only.
 */
export async function getViewerLocation(): Promise<ViewerLocation> {
  // Read the request first: this keeps every caller request-time, so builds never fetch from the API.
  const [cookieStore, headerStore] = await Promise.all([cookies(), headers()]);
  const markets = await getMarkets();
  const fallback = markets[0];

  const saved = parseSaved(cookieStore.get(locationCookie)?.value);
  const savedMarket = saved && markets.find((m) => m.country === saved.country);
  if (saved && savedMarket) {
    const language = savedMarket.languages.includes(saved.language)
      ? saved.language
      : languageForRegion(savedMarket.country, saved.region, savedMarket.languages);
    return build(savedMarket, language, saved.source, saved, markets);
  }

  const guess = guessFromAcceptLanguage(headerStore.get("accept-language"), markets);
  if (guess) return build(guess.market, guess.language, "browser", undefined, markets);

  return build(fallback, languageForRegion(fallback.country, undefined, fallback.languages), "default", undefined, markets);
}

function build(
  market: Market,
  language: string,
  source: ViewerLocation["source"],
  saved: SavedLocation | undefined,
  markets: Market[],
): ViewerLocation {
  return {
    country: market.country,
    countryName: market.name,
    region: saved?.region,
    regionName: saved?.regionName,
    city: saved?.city,
    language,
    languageName: languageName(language),
    languages: [language, ...market.languages.filter((l) => l !== language)],
    source,
    markets,
  };
}

function parseSaved(value: string | undefined): SavedLocation | undefined {
  if (!value) return undefined;
  try {
    const parsed = JSON.parse(value) as Partial<SavedLocation>;
    if (typeof parsed.country !== "string" || typeof parsed.language !== "string") return undefined;
    return {
      country: parsed.country.toUpperCase(),
      region: typeof parsed.region === "string" ? parsed.region : undefined,
      regionName: typeof parsed.regionName === "string" ? parsed.regionName : undefined,
      city: typeof parsed.city === "string" ? parsed.city : undefined,
      language: parsed.language,
      source: parsed.source === "gps" ? "gps" : "manual",
    };
  } catch {
    return undefined;
  }
}

/** "te-IN,en;q=0.8" → India + Telugu. Only tags with a supported country count. */
function guessFromAcceptLanguage(header: string | null, markets: Market[]): { market: Market; language: string } | undefined {
  if (!header) return undefined;
  const tags = header.split(",").map((part) => part.split(";")[0].trim());
  for (const tag of tags) {
    const [lang, region] = tag.split("-");
    const market = region && markets.find((m) => m.country === region.toUpperCase());
    if (market) {
      const language = market.languages.includes(lang.toLowerCase())
        ? lang.toLowerCase()
        : languageForRegion(market.country, undefined, market.languages);
      return { market, language };
    }
  }
  return undefined;
}
