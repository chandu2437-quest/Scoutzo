"use server";

import { listExperiences } from "@/lib/api/experiences";
import type { PlanDetails } from "@/lib/api/plans";
import {
  getCurrentUser,
  problemMessage,
  sessionFetch,
  sessionGet,
  type CollectionSummary,
} from "@/lib/api/session";
import type { Schemas } from "@/lib/api/client";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";
import {
  parseDraft,
  saveErrors,
  toSaveBody,
  type BuilderDraft,
} from "@/lib/plan-builder";
import { experiencePhoto } from "@/lib/photos";
import { ideaTemplate, type PlanTemplate } from "@/lib/plan-templates";

/** Something the builder's picker can add: a title or an idea, with a thumbnail. */
export type PickerOption = {
  type: "title" | "experience";
  id: string;
  title: string;
  note: string | null;
  image: { type: "poster" | "url"; value: string } | null;
};

/** Editorial ideas, the plan's occasion first when known. */
export async function builderIdeas(): Promise<PickerOption[]> {
  const ideas = await listExperiences({ pageSize: 100 });
  return ideas.items.map((e) => {
    const photo = experiencePhoto({ id: e.id });
    return {
      type: "experience",
      id: e.id,
      title: e.title,
      note: e.summary,
      image: photo ? { type: "url", value: photo.src } : null,
    };
  });
}

/** Ideas with two or more steps ("Dinner and a movie") as builder templates, in the editorial order. */
export async function builderTemplates(): Promise<PlanTemplate[]> {
  const ideas = await listExperiences({ pageSize: 100 });
  return ideas.items
    .map((e) => ideaTemplate(e))
    .filter((t): t is PlanTemplate => t !== null);
}

/** Everything the viewer saved (all collections), newest first. Null when signed out. */
export async function builderSaved(): Promise<PickerOption[] | null> {
  if (!(await getCurrentUser())) return null;
  const collections = await sessionGet<CollectionSummary[]>("/api/collections");
  const seen = new Set<string>();
  const out: PickerOption[] = [];
  for (const c of collections ?? []) {
    const r = await sessionFetch<Schemas["CollectionDetails"]>(
      `/api/collections/${encodeURIComponent(c.id)}?pageSize=100`,
    );
    if (!r.ok) continue;
    for (const i of r.data.items.items) {
      const key = `${i.itemType}:${i.itemId}`;
      if (seen.has(key) || !i.available) continue;
      seen.add(key);
      const photo =
        i.itemType === "experience" ? experiencePhoto({ id: i.itemId }) : null;
      out.push({
        type: i.itemType,
        id: i.itemId,
        title: i.title ?? "",
        note:
          i.itemType === "title"
            ? [i.releaseYear, i.kind].filter(Boolean).join(" · ") || null
            : i.summary,
        image: i.posterPath
          ? { type: "poster", value: i.posterPath }
          : photo
            ? { type: "url", value: photo.src }
            : null,
      });
    }
  }
  return out;
}

export type SaveResult =
  | { ok: true; planId: string; etag: string | null }
  | { ok: false; signedOut: true }
  | { ok: false; conflict: true; error: string }
  | { ok: false; error: string; field?: string };

/**
 * Saves the builder's draft in one call. New plans: POST /api/plans with the draft's id (a retry or the import after signing
 * in returns the same plan). Existing plans: PUT /api/plans/{id} with If-Match, so a change made elsewhere since opening is
 * never overwritten silently (→ { conflict }); `overwrite` is the user's explicit "save mine over it". `schedule` only adds
 * the checks scheduling needs (a date); the builder then opens the schedule dialog on the saved plan.
 */
export async function saveBuilderPlan(
  raw: BuilderDraft,
  schedule: boolean,
  overwrite = false,
): Promise<SaveResult> {
  const draft = parseDraft(raw);
  if (!draft)
    return { ok: false, error: "The plan couldn't be read. Try again." };
  if (!(await getCurrentUser())) return { ok: false, signedOut: true };
  const problem = saveErrors(draft, schedule)[0];
  if (problem) return { ok: false, error: problem.text, field: problem.field };
  const body = toSaveBody(draft);

  if (draft.planId) {
    const id = encodeURIComponent(draft.planId);
    let etag = draft.etag;
    if (overwrite || !etag) {
      const current = await sessionFetch<PlanDetails>(`/api/plans/${id}`);
      if (!current.ok)
        return { ok: false, error: "This plan no longer exists." };
      etag = current.data.version ?? null;
    }
    const saved = await sessionFetch<PlanDetails>(`/api/plans/${id}`, {
      method: "PUT",
      // Scheduling is its own confirmed step (the schedule dialog), so saves never change the status.
      body: { ...body, status: null },
      headers: { "If-Match": `"${etag ?? ""}"` },
    });
    if (saved.ok)
      return {
        ok: true,
        planId: draft.planId,
        etag: saved.data.version ?? null,
      };
    if (saved.status === 412)
      return {
        ok: false,
        conflict: true,
        error: "This plan was changed somewhere else since you opened it.",
      };
    if (saved.status === 404)
      return { ok: false, error: "This plan no longer exists." };
    return {
      ok: false,
      error: problemMessage(saved, "Couldn't save the plan."),
      field: Object.keys(saved.problem?.errors ?? {})[0],
    };
  }

  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  const created = await sessionFetch<PlanDetails>("/api/plans", {
    method: "POST",
    body: {
      ...body,
      occasion: null,
      timeZone: time.timeZone,
      country: location.country,
      clientDraftId: draft.clientDraftId,
      status: null,
    },
  });
  if (!created.ok)
    return {
      ok: false,
      error: problemMessage(created, "Couldn't save the plan."),
      field: Object.keys(created.problem?.errors ?? {})[0],
    };
  return {
    ok: true,
    planId: created.data.plan.id,
    etag: created.data.version ?? null,
  };
}
