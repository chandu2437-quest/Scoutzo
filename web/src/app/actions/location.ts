"use server";

import { cookies } from "next/headers";
import { getMarkets } from "@/lib/api/reference";
import { locationCookie, type SavedLocation } from "@/lib/region-language";

export type SaveLocationResult = { ok: true } | { ok: false; error: string };

/** Saves the visitor's location choice in a cookie (no coordinates). The current page re-renders with it. */
export async function saveLocation(input: SavedLocation): Promise<SaveLocationResult> {
  const markets = await getMarkets();
  const market = markets.find((m) => m.country === input.country?.toUpperCase());
  if (!market) {
    return { ok: false, error: "Scoutzo isn't available in that country yet." };
  }
  if (!market.languages.includes(input.language)) {
    return { ok: false, error: "That language isn't available for this country." };
  }

  const clean = (value: unknown, max: number) =>
    typeof value === "string" && value.trim() ? value.trim().slice(0, max) : undefined;
  const value: SavedLocation = {
    country: market.country,
    region: clean(input.region, 8)?.toUpperCase(),
    regionName: clean(input.regionName, 64),
    city: clean(input.city, 64),
    language: input.language,
    source: input.source === "gps" ? "gps" : "manual",
  };

  (await cookies()).set(locationCookie, JSON.stringify(value), {
    path: "/",
    maxAge: 60 * 60 * 24 * 365,
    sameSite: "lax",
    secure: process.env.NODE_ENV === "production",
  });
  return { ok: true };
}
