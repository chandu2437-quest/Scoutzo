import { languageForRegion, type SavedLocation } from "./region-language";

type MarketInfo = { country: string; name: string; languages: string[] };

export type DetectResult = { ok: true; location: SavedLocation } | { ok: false; error: string };

/**
 * Asks the browser for the device's position (shows the permission prompt), then turns it into a country,
 * state and city with BigDataCloud's free client-side reverse geocoder. Coordinates are rounded to about
 * 1 km before they leave the browser, and are never stored.
 */
export async function detectLocation(markets: MarketInfo[]): Promise<DetectResult> {
  if (typeof navigator === "undefined" || !("geolocation" in navigator)) {
    return { ok: false, error: "This browser can't share its location. Choose your country below instead." };
  }

  let position: GeolocationPosition;
  try {
    position = await new Promise((resolve, reject) =>
      navigator.geolocation.getCurrentPosition(resolve, reject, { enableHighAccuracy: false, timeout: 15000, maximumAge: 60 * 60 * 1000 }),
    );
  } catch (error) {
    const denied = (error as GeolocationPositionError)?.code === 1;
    return {
      ok: false,
      error: denied
        ? "Location access was blocked. Allow it in your browser's site settings, or choose below."
        : "We couldn't get your location right now. Try again, or choose below.",
    };
  }

  const latitude = position.coords.latitude.toFixed(2);
  const longitude = position.coords.longitude.toFixed(2);
  let place: { countryCode?: string; countryName?: string; principalSubdivision?: string; principalSubdivisionCode?: string; city?: string; locality?: string };
  try {
    const response = await fetch(
      `https://api.bigdatacloud.net/data/reverse-geocode-client?latitude=${latitude}&longitude=${longitude}&localityLanguage=en`,
    );
    if (!response.ok) throw new Error(String(response.status));
    place = await response.json();
  } catch {
    return { ok: false, error: "We couldn't look up where that is. Try again, or choose below." };
  }

  const market = markets.find((m) => m.country === place.countryCode?.toUpperCase());
  if (!market) {
    return { ok: false, error: `Scoutzo isn't available in ${place.countryName ?? "your country"} yet. Choose a country below.` };
  }

  const region = place.principalSubdivisionCode?.split("-")[1];
  return {
    ok: true,
    location: {
      country: market.country,
      region,
      regionName: place.principalSubdivision || undefined,
      city: place.city || place.locality || undefined,
      language: languageForRegion(market.country, region, market.languages),
      source: "gps",
    },
  };
}
