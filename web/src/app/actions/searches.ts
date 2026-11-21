"use server";

import { refresh } from "next/cache";
import { sessionFetch, type ApiResult } from "@/lib/api/session";

export type RecentSearchKind = "idea" | "movie";

/**
 * Remembers an idea opened or a title search for the signed-in visitor (the API ignores it for signed-out visitors with a
 * 401, which is fine). Cuisine and area searches are remembered by the API itself. Never throws.
 */
export async function rememberSearch(kind: RecentSearchKind, value: string, label?: string): Promise<void> {
  const trimmed = value.trim();
  if (!trimmed || trimmed.length > 200 || (kind !== "idea" && kind !== "movie")) return;
  try {
    await sessionFetch("/api/users/me/recent-searches", { method: "POST", body: { kind, value: trimmed, label: label?.trim().slice(0, 100) || undefined } });
  } catch {
    // Remembering is best effort.
  }
}

export async function forgetSearch(id: string): Promise<boolean> {
  if (!/^[0-9a-f-]{36}$/i.test(id)) return false;
  const result: ApiResult<unknown> = await sessionFetch(`/api/users/me/recent-searches/${id}`, { method: "DELETE" });
  if (result.ok) refresh();
  return result.ok;
}

export async function clearSearches(): Promise<boolean> {
  const result: ApiResult<unknown> = await sessionFetch("/api/users/me/recent-searches", { method: "DELETE" });
  if (result.ok) refresh();
  return result.ok;
}
