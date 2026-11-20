import "server-only";

import { cacheLife } from "next/cache";
import { apiGet, type Schemas } from "./client";

export type Market = Schemas["Market"];

export async function getMarkets(): Promise<Market[]> {
  "use cache";
  cacheLife("hours");
  return (await apiGet<Market[]>("/api/markets")) ?? [];
}

/** Resolves a `?country=` value to a supported market, falling back to the first configured market. */
export function resolveMarket(markets: Market[], country: string | string[] | undefined): Market | undefined {
  const value = (Array.isArray(country) ? country[0] : country)?.toUpperCase();
  return markets.find((m) => m.country === value) ?? markets[0];
}
