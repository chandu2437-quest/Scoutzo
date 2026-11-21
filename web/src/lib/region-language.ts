/**
 * Picks the language to show first for a place. Shared by the server (cookie defaults) and the
 * browser (GPS lookups), so it must stay free of server-only imports.
 */

/** Indian states and union territories whose main language Scoutzo supports (ISO 3166-2 subdivision codes). */
const indianRegionLanguage: Record<string, string> = {
  TG: "te", // Telangana (current code)
  TS: "te", // Telangana (code still used by many geocoders)
  AP: "te", // Andhra Pradesh
  TN: "ta", // Tamil Nadu
  PY: "ta", // Puducherry
  KL: "ml", // Kerala
  LD: "ml", // Lakshadweep
};

/**
 * @param country ISO 3166-1 alpha-2, e.g. "IN".
 * @param region ISO 3166-2 subdivision without the country prefix, e.g. "TG".
 * @param marketLanguages The market's languages in priority order (from GET /api/markets).
 */
export function languageForRegion(country: string, region: string | undefined, marketLanguages: string[]): string {
  if (country === "IN") {
    const regional = region ? indianRegionLanguage[region.toUpperCase()] : undefined;
    // Elsewhere in India, Hindi is the most widely understood of the supported languages.
    const language = regional ?? "hi";
    if (marketLanguages.includes(language)) return language;
  }
  if (country === "US" && marketLanguages.includes("en")) return "en";
  return marketLanguages[0] ?? "en";
}

/** The location a visitor chose or that was detected. Stored in a cookie; never includes coordinates. */
export type SavedLocation = {
  country: string;
  /** ISO 3166-2 subdivision code without the country prefix, e.g. "TG". */
  region?: string;
  regionName?: string;
  city?: string;
  language: string;
  source: "gps" | "manual";
};

export const locationCookie = "scoutzo-location";
