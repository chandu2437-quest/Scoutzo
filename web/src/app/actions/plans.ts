"use server";

import { refresh } from "next/cache";
import { redirect } from "next/navigation";
import type { PlanDetails, PlanItemView, PlanSummary } from "@/lib/api/plans";
import { problemMessage, sessionFetch } from "@/lib/api/session";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";

export type PlanFormResult = { error?: string; ok?: boolean };
export type AddToPlanResult = { ok: true; planId: string; planTitle: string } | { ok: false; error: string; signedOut?: boolean };

const uuid = /^[0-9a-f-]{36}$/i;

/** New plans use the browser's time zone when known, otherwise the country's default (the API needs one). */
async function newPlanBody(fields: { title?: string; occasion?: string | null; startDate?: string | null }) {
  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  return {
    title: fields.title?.trim() || null,
    occasion: fields.occasion || null,
    timeZone: time.timeZone,
    startDate: fields.startDate || null,
    endDate: null,
    country: location.country,
  };
}

/** "New plan" form on My Plans: creates the plan and opens it. */
export async function createPlanForm(_: PlanFormResult, form: FormData): Promise<PlanFormResult> {
  const created = await sessionFetch<PlanDetails>("/api/plans", {
    method: "POST",
    body: await newPlanBody({
      title: String(form.get("title") ?? ""),
      occasion: String(form.get("occasion") ?? ""),
      startDate: String(form.get("startDate") ?? ""),
    }),
  });
  if (!created.ok) return { error: problemMessage(created, "Couldn't create the plan.") };
  redirect(`/plans/${created.data.plan.id}`);
}

/** What "Add to plan" can add: an idea, a title, or a real place (saved as a step with its address and Maps link). */
export type PlanAddable = { type: "experience" | "title"; id: string } | { type: "place"; name: string; notes: string };

/** "Add to plan" from an idea, title or place: into an existing plan, or a new one ("new"). */
export async function addToPlan(planId: string, item: PlanAddable, occasion?: string | null): Promise<AddToPlanResult> {
  const valid = item.type === "place" ? item.name.trim().length > 0 : uuid.test(item.id);
  if (!valid || (planId !== "new" && !uuid.test(planId))) return { ok: false, error: "Couldn't add it to the plan." };

  let target = { id: planId, title: "" };
  if (planId === "new") {
    const created = await sessionFetch<PlanDetails>("/api/plans", { method: "POST", body: await newPlanBody({ occasion }) });
    if (!created.ok) {
      return { ok: false, error: problemMessage(created, "Couldn't create a plan."), signedOut: created.status === 401 };
    }
    target = { id: created.data.plan.id, title: created.data.plan.title };
  }

  const added = await sessionFetch<PlanItemView>(`/api/plans/${target.id}/items`, {
    method: "POST",
    body:
      item.type === "place"
        ? { itemType: "custom", referenceId: null, title: item.name.slice(0, 120), startsAt: null, endsAt: null, estimatedCost: null, notes: item.notes.slice(0, 1000) }
        : { itemType: item.type, referenceId: item.id, title: null, startsAt: null, endsAt: null, estimatedCost: null, notes: null },
  });
  if (!added.ok) {
    return { ok: false, error: problemMessage(added, "Couldn't add it to the plan."), signedOut: added.status === 401 };
  }

  if (!target.title) {
    const plan = await sessionFetch<PlanDetails>(`/api/plans/${target.id}`);
    target.title = plan.ok ? plan.data.plan.title : "your plan";
  }
  return { ok: true, planId: target.id, planTitle: target.title };
}

/** Plans to offer in "Add to plan" menus: drafts and upcoming. */
export async function plansForPicker(): Promise<PlanSummary[] | null> {
  const result = await sessionFetch<PlanSummary[]>("/api/plans");
  if (!result.ok) return null;
  return result.data.filter((p) => p.status === "draft" || p.status === "scheduled");
}

/** The plan's details form: title, dates, budget, notes. */
export async function updatePlanForm(planId: string, _: PlanFormResult, form: FormData): Promise<PlanFormResult> {
  const startDate = String(form.get("startDate") ?? "");
  const endDate = String(form.get("endDate") ?? "");
  const budget = String(form.get("budget") ?? "").trim();
  const result = await sessionFetch<PlanDetails>(`/api/plans/${planId}`, {
    method: "PATCH",
    body: {
      title: String(form.get("title") ?? ""),
      notes: String(form.get("notes") ?? ""),
      timeZone: null,
      startDate: startDate || null,
      endDate: startDate ? endDate || startDate : null,
      clearDates: !startDate,
      budgetAmount: budget ? Number(budget) : null,
      clearBudget: !budget,
      currency: null,
      status: null,
    },
  });
  if (!result.ok) return { error: problemMessage(result, "Couldn't save the plan.") };
  refresh();
  return { ok: true };
}

export async function setPlanStatus(planId: string, status: "draft" | "scheduled" | "completed" | "cancelled"): Promise<PlanFormResult> {
  const result = await sessionFetch(`/api/plans/${planId}`, { method: "PATCH", body: { status } });
  if (!result.ok) return { error: problemMessage(result, "Couldn't change the plan's status.") };
  refresh();
  return { ok: true };
}

export async function deletePlan(planId: string) {
  await sessionFetch(`/api/plans/${planId}`, { method: "DELETE" });
  redirect("/plans");
}

/** "Add your own" form: a custom step with an optional time. */
export async function addCustomItemForm(planId: string, _: PlanFormResult, form: FormData): Promise<PlanFormResult> {
  if (missingDay(form)) return { error: "Pick a day for that time." };
  const result = await sessionFetch(`/api/plans/${planId}/items`, {
    method: "POST",
    body: {
      itemType: "custom",
      referenceId: null,
      title: String(form.get("title") ?? ""),
      startsAt: localDateTime(form, "start"),
      endsAt: null,
      estimatedCost: null,
      notes: null,
    },
  });
  if (!result.ok) return { error: problemMessage(result, "Couldn't add that.") };
  refresh();
  return { ok: true };
}

/** One item's edit form: time, cost, notes (and title for custom items). */
export async function updateItemForm(planId: string, itemId: string, _: PlanFormResult, form: FormData): Promise<PlanFormResult> {
  if (missingDay(form)) return { error: "Pick a day for that time." };
  const cost = String(form.get("cost") ?? "").trim();
  const result = await sessionFetch(`/api/plans/${planId}/items/${itemId}`, {
    method: "PUT",
    body: {
      title: form.has("title") ? String(form.get("title")) : null,
      startsAt: localDateTime(form, "start"),
      endsAt: localDateTime(form, "end"),
      estimatedCost: cost ? Number(cost) : null,
      notes: String(form.get("notes") ?? ""),
    },
  });
  if (!result.ok) return { error: problemMessage(result, "Couldn't save that item.") };
  refresh();
  return { ok: true };
}

export async function removeItem(planId: string, itemId: string) {
  await sessionFetch(`/api/plans/${planId}/items/${itemId}`, { method: "DELETE" });
  refresh();
}

/** Moves an item one place up or down. */
export async function moveItem(planId: string, itemId: string, direction: -1 | 1): Promise<PlanFormResult> {
  const plan = await sessionFetch<PlanDetails>(`/api/plans/${planId}`);
  if (!plan.ok) return { error: "Couldn't reorder." };
  const ids = plan.data.items.map((i) => i.id);
  const from = ids.indexOf(itemId);
  const to = from + direction;
  if (from < 0 || to < 0 || to >= ids.length) return {};
  [ids[from], ids[to]] = [ids[to], ids[from]];
  const result = await sessionFetch(`/api/plans/${planId}/items/reorder`, { method: "POST", body: { itemIds: ids } });
  if (!result.ok) return { error: problemMessage(result, "Couldn't reorder.") };
  refresh();
  return { ok: true };
}

/** A time was entered without a day (only possible on an undated plan): say so instead of dropping it. */
function missingDay(form: FormData): boolean {
  const time = String(form.get("startTime") ?? "") || String(form.get("endTime") ?? "");
  return time !== "" && !/^\d{4}-\d{2}-\d{2}$/.test(String(form.get("startDate") ?? ""));
}

/**
 * "<prefix>Date" + "<prefix>Time" form fields → "yyyy-MM-ddTHH:mm:00" (local, no offset), or null.
 * An end time without its own date is on the start's day.
 */
function localDateTime(form: FormData, prefix: string): string | null {
  const date = String(form.get(`${prefix}Date`) ?? form.get("startDate") ?? "");
  const time = String(form.get(`${prefix}Time`) ?? "");
  return /^\d{4}-\d{2}-\d{2}$/.test(date) && /^\d{2}:\d{2}$/.test(time) ? `${date}T${time}:00` : null;
}
