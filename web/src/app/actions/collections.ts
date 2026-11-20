"use server";

import { redirect } from "next/navigation";
import { problemMessage, sessionFetch, type CollectionMembership, type CollectionSummary } from "@/lib/api/session";

export type MembershipResult = { ok: true; membership: CollectionMembership[] } | { ok: false; error: string; signedOut?: boolean };

/** What can be saved: a catalog title or an experience. */
export type SavedRef = { type: "title" | "experience"; id: string };

function isSavedRef(item: SavedRef): boolean {
  return (item.type === "title" || item.type === "experience") && /^[0-9a-f-]{36}$/i.test(item.id);
}

async function membershipFor(item: SavedRef): Promise<MembershipResult> {
  const result = await sessionFetch<CollectionMembership[]>(
    `/api/collections/membership?itemType=${item.type}&itemId=${encodeURIComponent(item.id)}`,
  );
  return result.ok ? { ok: true, membership: result.data } : { ok: false, error: "Couldn't load your collections.", signedOut: result.status === 401 };
}

/** Saves an item to a collection, or removes it. Already saved / already removed count as success. */
export async function setSaved(collectionId: string, item: SavedRef, save: boolean): Promise<MembershipResult> {
  if (!isSavedRef(item)) return { ok: false, error: "Couldn't update your collection." };
  const result = save
    ? await sessionFetch(`/api/collections/${encodeURIComponent(collectionId)}/items`, { method: "POST", body: { itemType: item.type, itemId: item.id } })
    : await sessionFetch(`/api/collections/${encodeURIComponent(collectionId)}/items/${item.type}/${item.id}`, { method: "DELETE" });

  const harmless = (save && result.status === 409) || (!save && result.status === 404);
  if (!result.ok && !harmless) {
    return { ok: false, error: problemMessage(result, "Couldn't update your collection."), signedOut: result.status === 401 };
  }
  return membershipFor(item);
}

/** Creates a collection and, when an item is given, saves it there. */
export async function createCollection(name: string, item?: SavedRef): Promise<MembershipResult> {
  const created = await sessionFetch<CollectionSummary>("/api/collections", { method: "POST", body: { name } });
  if (!created.ok) {
    return { ok: false, error: problemMessage(created, "Couldn't create the collection."), signedOut: created.status === 401 };
  }
  if (!item) return { ok: true, membership: [] };
  return setSaved(created.data.id, item, true);
}

export type FormResult = { error?: string };

export async function createCollectionForm(_: FormResult, form: FormData): Promise<FormResult> {
  const result = await createCollection(String(form.get("name") ?? ""));
  if (!result.ok) return { error: result.error };
  redirect("/saved");
}

export async function renameCollection(id: string, _: FormResult, form: FormData): Promise<FormResult> {
  const result = await sessionFetch(`/api/collections/${id}`, { method: "PATCH", body: { name: String(form.get("name") ?? "") } });
  return result.ok ? {} : { error: problemMessage(result, "Couldn't rename the collection.") };
}

export async function deleteCollection(id: string) {
  await sessionFetch(`/api/collections/${id}`, { method: "DELETE" });
  redirect("/saved");
}

export async function removeFromCollection(collectionId: string, item: SavedRef) {
  if (isSavedRef(item)) {
    await sessionFetch(`/api/collections/${encodeURIComponent(collectionId)}/items/${item.type}/${item.id}`, { method: "DELETE" });
  }
  redirect(`/saved/${collectionId}`);
}
