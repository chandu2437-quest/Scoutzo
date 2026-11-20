"use server";

import { redirect } from "next/navigation";
import { problemMessage, sessionFetch, type CollectionMembership, type CollectionSummary } from "@/lib/api/session";

export type MembershipResult = { ok: true; membership: CollectionMembership[] } | { ok: false; error: string; signedOut?: boolean };

async function membershipFor(titleId: string): Promise<MembershipResult> {
  const result = await sessionFetch<CollectionMembership[]>(`/api/collections/membership?itemType=title&itemId=${encodeURIComponent(titleId)}`);
  return result.ok ? { ok: true, membership: result.data } : { ok: false, error: "Couldn't load your collections.", signedOut: result.status === 401 };
}

/** Saves a title to a collection, or removes it. Already saved / already removed count as success. */
export async function setSaved(collectionId: string, titleId: string, save: boolean): Promise<MembershipResult> {
  const result = save
    ? await sessionFetch(`/api/collections/${collectionId}/items`, { method: "POST", body: { itemType: "title", itemId: titleId } })
    : await sessionFetch(`/api/collections/${collectionId}/items/title/${titleId}`, { method: "DELETE" });

  const harmless = (save && result.status === 409) || (!save && result.status === 404);
  if (!result.ok && !harmless) {
    return { ok: false, error: problemMessage(result, "Couldn't update your collection."), signedOut: result.status === 401 };
  }
  return membershipFor(titleId);
}

/** Creates a collection and, when a title is given, saves it there. */
export async function createCollection(name: string, titleId?: string): Promise<MembershipResult> {
  const created = await sessionFetch<CollectionSummary>("/api/collections", { method: "POST", body: { name } });
  if (!created.ok) {
    return { ok: false, error: problemMessage(created, "Couldn't create the collection."), signedOut: created.status === 401 };
  }
  if (!titleId) return { ok: true, membership: [] };
  return setSaved(created.data.id, titleId, true);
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

export async function removeFromCollection(collectionId: string, titleId: string) {
  await sessionFetch(`/api/collections/${collectionId}/items/title/${titleId}`, { method: "DELETE" });
  redirect(`/saved/${collectionId}`);
}
