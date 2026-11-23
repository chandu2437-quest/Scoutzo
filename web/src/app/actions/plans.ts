"use server";

import { refresh } from "next/cache";
import { redirect } from "next/navigation";
import type {
  PlanDetails,
  PlanItemView,
  PlanSummary,
  PlanReminders,
  PlanValidation,
} from "@/lib/api/plans";
import { problemMessage, sessionFetch } from "@/lib/api/session";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";

export type PlanFormResult = { error?: string; ok?: boolean };
export type AddToPlanResult =
  | { ok: true; planId: string; planTitle: string }
  | { ok: false; error: string; signedOut?: boolean };

const uuid = /^[0-9a-f-]{36}$/i;

/** New plans use the browser's time zone when known, otherwise the country's default (the API needs one). */
async function newPlanBody(fields: {
  title?: string;
  occasion?: string | null;
  startDate?: string | null;
  startTime?: string | null;
  area?: string | null;
}) {
  const location = await getViewerLocation();
  const time = await getViewerTime(location.country);
  return {
    title: fields.title?.trim() || null,
    occasion: fields.occasion || null,
    timeZone: time.timeZone,
    startDate: fields.startDate || null,
    endDate: null,
    country: location.country,
    startTime:
      fields.startDate && fields.startTime ? `${fields.startTime}:00` : null,
    area: fields.area?.trim() || null,
  };
}

export type PlaceKind = "restaurant" | "activity" | "getaway";
export type PlanAddable =
  | { type: "experience" | "title"; id: string }
  | {
      type: "place";
      name: string;
      placeId: string | null;
      kind?: PlaceKind | null;
    }
  | {
      /** A screening from the showtimes provider: a timed step at the cinema (booking stays separate). */
      type: "showtime";
      titleId: string;
      movieTitle: string;
      cinemaName: string;
      /** Local "yyyy-MM-dd", start and end "HH:mm" (end may be past midnight). */
      date: string;
      start: string;
      end: string | null;
      provider: string;
    };

const placeIdPattern = /^[A-Za-z0-9_-]{1,300}$/;

/** "Add to plan" from an idea, title or place: into an existing plan, or a new one ("new"). */
/**
 * `targetItemId` (places only): set the place as where that existing step happens, instead of adding a new step.
 */
export async function addToPlan(
  planId: string,
  item: PlanAddable,
  occasion?: string | null,
  targetItemId?: string | null,
): Promise<AddToPlanResult> {
  const valid =
    item.type === "place"
      ? item.name.trim().length > 0 &&
        (item.placeId === null || placeIdPattern.test(item.placeId))
      : item.type === "showtime"
        ? uuid.test(item.titleId) &&
          /^\d{4}-\d{2}-\d{2}$/.test(item.date) &&
          /^\d{2}:\d{2}$/.test(item.start) &&
          (item.end === null || /^\d{2}:\d{2}$/.test(item.end)) &&
          item.cinemaName.trim().length > 0
        : uuid.test(item.id);
  if (
    !valid ||
    (planId !== "new" && !uuid.test(planId)) ||
    (targetItemId && !uuid.test(targetItemId))
  ) {
    return { ok: false, error: "Couldn't add it to the plan." };
  }

  if (item.type === "place" && targetItemId && planId !== "new") {
    const set = await sessionFetch<PlanItemView>(
      `/api/plans/${planId}/items/${targetItemId}/place`,
      {
        method: "PUT",
        body: {
          placeId: item.placeId,
          name: item.name.trim().slice(0, 120),
          kind: item.kind ?? null,
        },
      },
    );
    if (!set.ok)
      return {
        ok: false,
        error: problemMessage(set, "Couldn't set the place."),
        signedOut: set.status === 401,
      };
    const plan = await sessionFetch<PlanDetails>(`/api/plans/${planId}`);
    refresh();
    return {
      ok: true,
      planId,
      planTitle: plan.ok ? plan.data.plan.title : "your plan",
    };
  }

  let target = { id: planId, title: "" };
  if (planId === "new") {
    const created = await sessionFetch<PlanDetails>("/api/plans", {
      method: "POST",
      body: await newPlanBody(
        item.type === "showtime"
          ? {
              title: item.movieTitle,
              occasion: occasion ?? "movie-night",
              startDate: item.date,
              startTime: item.start,
            }
          : { occasion },
      ),
    });
    if (!created.ok) {
      return {
        ok: false,
        error: problemMessage(created, "Couldn't create a plan."),
        signedOut: created.status === 401,
      };
    }
    target = { id: created.data.plan.id, title: created.data.plan.title };
  }

  const added = await sessionFetch<PlanItemView>(
    `/api/plans/${target.id}/items`,
    {
      method: "POST",
      body:
        item.type === "showtime"
          ? showtimeStep(item)
          : item.type === "place"
          ? {
              itemType: "custom",
              referenceId: null,
              title: item.name.trim().slice(0, 120),
              startsAt: null,
              endsAt: null,
              estimatedCost: null,
              notes: null,
              placeId: item.placeId,
              placeName: item.name.trim().slice(0, 120),
              placeKind: item.kind ?? null,
            }
          : {
              itemType: item.type,
              referenceId: item.id,
              title: null,
              startsAt: null,
              endsAt: null,
              estimatedCost: null,
              notes: null,
              placeId: null,
              placeName: null,
              placeKind: null,
            },
    },
  );
  if (!added.ok) {
    return {
      ok: false,
      error: problemMessage(added, "Couldn't add it to the plan."),
      signedOut: added.status === 401,
    };
  }

  if (!target.title) {
    const plan = await sessionFetch<PlanDetails>(`/api/plans/${target.id}`);
    target.title = plan.ok ? plan.data.plan.title : "your plan";
  }
  // When added from the plan's own page, show the new step straight away.
  refresh();
  return { ok: true, planId: target.id, planTitle: target.title };
}

/** Plans to offer in "Add to plan" menus: drafts and upcoming. */
export async function plansForPicker(): Promise<PlanSummary[] | null> {
  const result = await sessionFetch<PlanSummary[]>("/api/plans");
  if (!result.ok) return null;
  return result.data.filter(
    (p) => p.status === "draft" || p.status === "scheduled",
  );
}

/** The event's details form: title, date and time, area, budget, notes. */
export async function updatePlanForm(
  planId: string,
  _: PlanFormResult,
  form: FormData,
): Promise<PlanFormResult> {
  const startDate = String(form.get("startDate") ?? "");
  const endDate = String(form.get("endDate") ?? "");
  const budget = String(form.get("budget") ?? "").trim();
  const startTime = String(form.get("startTime") ?? "");
  const endTime = String(form.get("endTime") ?? "");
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
      startTime: startDate && startTime ? `${startTime}:00` : null,
      endTime: startDate && startTime && endTime ? `${endTime}:00` : null,
      clearTimes: !startDate || !startTime,
      area: String(form.get("area") ?? ""),
      guests: null,
    },
  });
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't save the plan.") };
  refresh();
  return { ok: true };
}

export async function setPlanStatus(
  planId: string,
  status: "draft" | "scheduled" | "completed" | "cancelled",
): Promise<PlanFormResult> {
  const result = await sessionFetch(`/api/plans/${planId}`, {
    method: "PATCH",
    body: { status },
  });
  if (!result.ok)
    return {
      error: problemMessage(result, "Couldn't change the plan's status."),
    };
  refresh();
  return { ok: true };
}

export async function deletePlan(planId: string) {
  await sessionFetch(`/api/plans/${planId}`, { method: "DELETE" });
  redirect("/plans");
}

/** "Add your own" form: a custom step with an optional time. */
export async function addCustomItemForm(
  planId: string,
  _: PlanFormResult,
  form: FormData,
): Promise<PlanFormResult> {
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
      placeId: null,
      placeName: null,
      placeKind: null,
    },
  });
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't add that.") };
  refresh();
  return { ok: true };
}

/** One item's edit form: time, cost, notes (and title for custom items). */
export async function updateItemForm(
  planId: string,
  itemId: string,
  _: PlanFormResult,
  form: FormData,
): Promise<PlanFormResult> {
  if (missingDay(form)) return { error: "Pick a day for that time." };
  const cost = String(form.get("cost") ?? "").trim();
  const result = await sessionFetch(`/api/plans/${planId}/items/${itemId}`, {
    method: "PUT",
    body: {
      title: form.has("title") ? String(form.get("title")) : null,
      startsAt: localDateTime(form, "start"),
      endsAt: localDateTime(form, "end"),
      estimatedCost: cost ? Number(cost) : null,
      // Set in the builder; this form keeps them as they are.
      costBasis: String(form.get("costBasis") ?? "") || null,
      quantity: Number(form.get("quantity")) || null,
      durationMinutes: Number(form.get("durationMinutes")) || null,
      notes: String(form.get("notes") ?? ""),
    },
  });
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't save that item.") };
  refresh();
  return { ok: true };
}

export async function removeItem(planId: string, itemId: string) {
  await sessionFetch(`/api/plans/${planId}/items/${itemId}`, {
    method: "DELETE",
  });
  refresh();
}

/** Moves an item one place up or down. */
export async function moveItem(
  planId: string,
  itemId: string,
  direction: -1 | 1,
): Promise<PlanFormResult> {
  const plan = await sessionFetch<PlanDetails>(`/api/plans/${planId}`);
  if (!plan.ok) return { error: "Couldn't reorder." };
  const ids = plan.data.items.map((i) => i.id);
  const from = ids.indexOf(itemId);
  const to = from + direction;
  if (from < 0 || to < 0 || to >= ids.length) return {};
  [ids[from], ids[to]] = [ids[to], ids[from]];
  const result = await sessionFetch(`/api/plans/${planId}/items/reorder`, {
    method: "POST",
    body: { itemIds: ids },
  });
  if (!result.ok) return { error: problemMessage(result, "Couldn't reorder.") };
  refresh();
  return { ok: true };
}

/** A time was entered without a day (only possible on an undated plan): say so instead of dropping it. */
function missingDay(form: FormData): boolean {
  const time =
    String(form.get("startTime") ?? "") || String(form.get("endTime") ?? "");
  return (
    time !== "" &&
    !/^\d{4}-\d{2}-\d{2}$/.test(String(form.get("startDate") ?? ""))
  );
}

/**
 * "<prefix>Date" + "<prefix>Time" form fields → "yyyy-MM-ddTHH:mm:00" (local, no offset), or null.
 * An end time without its own date is on the start's day.
 */
/**
 * A screening as a fixed-time step: the movie (named from the catalog), its start and end (next day when it ends after midnight), the
 * cinema's name as the place (no map id: the showtimes provider isn't the places provider). Nothing says it's booked.
 */
function showtimeStep(item: Extract<PlanAddable, { type: "showtime" }>) {
  const nextDay = (date: string) => {
    const d = new Date(`${date}T00:00:00Z`);
    d.setUTCDate(d.getUTCDate() + 1);
    return d.toISOString().slice(0, 10);
  };
  const endDate = item.end && item.end < item.start ? nextDay(item.date) : item.date;
  const cinema = item.cinemaName.trim().slice(0, 80);
  return {
    itemType: "title",
    referenceId: item.titleId,
    title: null,
    startsAt: `${item.date}T${item.start}:00`,
    endsAt: item.end ? `${endDate}T${item.end}:00` : null,
    estimatedCost: null,
    notes: `Showtime from ${item.provider.slice(0, 40)}. Check the time and buy tickets on the cinema's booking site.`,
    placeId: null,
    placeName: cinema,
    placeKind: "activity",
  };
}

function localDateTime(form: FormData, prefix: string): string | null {
  const date = String(form.get(`${prefix}Date`) ?? form.get("startDate") ?? "");
  const time = String(form.get(`${prefix}Time`) ?? "");
  return /^\d{4}-\d{2}-\d{2}$/.test(date) && /^\d{2}:\d{2}$/.test(time)
    ? `${date}T${time}:00`
    : null;
}

export type PlanStep = {
  id: string;
  title: string;
  startsAt: string | null;
  placeName: string | null;
};

/** A plan's steps, for "Set as the place for…" choices. Null when signed out or not the viewer's plan. */
export async function planSteps(planId: string): Promise<PlanStep[] | null> {
  if (!uuid.test(planId)) return null;
  const plan = await sessionFetch<PlanDetails>(`/api/plans/${planId}`);
  if (!plan.ok) return null;
  return plan.data.items.map((i) => ({
    id: i.id,
    title: i.title,
    startsAt: i.startsAt,
    placeName: i.placeName ?? null,
  }));
}

export async function clearStepPlace(
  planId: string,
  itemId: string,
): Promise<PlanFormResult> {
  if (!uuid.test(planId) || !uuid.test(itemId))
    return { error: "Couldn't remove the place." };
  const result = await sessionFetch(
    `/api/plans/${planId}/items/${itemId}/place`,
    { method: "DELETE" },
  );
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't remove the place.") };
  refresh();
  return { ok: true };
}

/** Turns one of your own steps (e.g. a restaurant added on its own) into the place of another step. */
export async function mergeIntoStep(
  planId: string,
  itemId: string,
  targetItemId: string,
): Promise<PlanFormResult> {
  if (![planId, itemId, targetItemId].every((x) => uuid.test(x)))
    return { error: "Couldn't move it." };
  const result = await sessionFetch(
    `/api/plans/${planId}/items/${itemId}/use-as-place`,
    { method: "POST", body: { targetItemId } },
  );
  if (!result.ok) return { error: problemMessage(result, "Couldn't move it.") };
  refresh();
  return { ok: true };
}

/** Turns on the plan's read-only link and returns its token. */
/**
 * Creates a new share link (any earlier one stops working). The token comes back once; the API keeps only its hash.
 * expiry: 7d | 30d | never. showCosts: friends see estimated costs and the budget.
 */
export async function sharePlan(
  planId: string,
  options: { expiry?: "7d" | "30d" | "never"; showCosts?: boolean } = {},
): Promise<{ token: string; expiresAt: string | null } | { error: string }> {
  if (!uuid.test(planId)) return { error: "Couldn't share the plan." };
  const result = await sessionFetch<{
    token: string;
    expiresAt: string | null;
  }>(`/api/plans/${planId}/share`, {
    method: "POST",
    body: {
      expiry: options.expiry ?? "30d",
      showCosts: options.showCosts ?? false,
    },
  });
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't share the plan.") };
  refresh();
  return { token: result.data.token, expiresAt: result.data.expiresAt };
}

export async function unsharePlan(planId: string): Promise<PlanFormResult> {
  if (!uuid.test(planId)) return { error: "Couldn't stop sharing." };
  const result = await sessionFetch(`/api/plans/${planId}/share`, {
    method: "DELETE",
  });
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't stop sharing.") };
  refresh();
  return { ok: true };
}

/** Renames the plan (inline title edit on the event page). */
export async function renamePlan(
  planId: string,
  title: string,
): Promise<PlanFormResult> {
  if (!uuid.test(planId)) return { error: "Couldn't rename the plan." };
  const result = await sessionFetch(`/api/plans/${planId}`, {
    method: "PATCH",
    body: { title: title.trim() },
  });
  if (!result.ok)
    return { error: problemMessage(result, "Couldn't rename the plan.") };
  refresh();
  return { ok: true };
}

/**
 * Older saved evenings kept each stop's address and a Google Maps link in its notes instead of the place. This finds the
 * place by name and address, attaches it to the step (with its kind) and clears those notes.
 */
export async function repairStepPlace(
  planId: string,
  itemId: string,
  name: string,
  address: string | null,
  kind: PlaceKind,
): Promise<PlanFormResult> {
  if (!uuid.test(planId) || !uuid.test(itemId) || !name.trim())
    return { error: "Couldn't fix that place." };
  // The address names the area; the viewer's city is the fallback, so the search knows where to look.
  const location = await getViewerLocation();
  const found = await sessionFetch<{
    places: { place: { externalId: string; name: string } }[];
  }>("/api/discovery/places/browse", {
    method: "POST",
    body: {
      category: kind === "restaurant" ? "restaurants" : "activities",
      kind: null,
      query: name.replace(/\s+/g, " ").trim().slice(0, 60),
      country: location.country,
      city: location.city ?? null,
      area: address?.trim().slice(0, 100) || null,
      latitude: null,
      longitude: null,
      timeZone: null,
    },
  });
  const place = found.ok ? found.data.places[0]?.place : undefined;
  if (!place) return { error: "Couldn't find that place on the map." };
  const set = await sessionFetch(`/api/plans/${planId}/items/${itemId}/place`, {
    method: "PUT",
    body: { placeId: place.externalId, name: place.name, kind },
  });
  if (!set.ok)
    return { error: problemMessage(set, "Couldn't fix that place.") };
  const item = await sessionFetch<PlanDetails>(`/api/plans/${planId}`);
  const step = item.ok
    ? item.data.items.find((i) => i.id === itemId)
    : undefined;
  if (step) {
    await sessionFetch(`/api/plans/${planId}/items/${itemId}`, {
      method: "PUT",
      body: {
        title: step.itemType === "custom" ? step.title : null,
        startsAt: step.startsAt,
        endsAt: step.endsAt,
        estimatedCost: step.estimatedCost,
        costBasis: step.costBasis,
        quantity: step.quantity,
        durationMinutes: step.durationMinutes,
        notes: "",
      },
    });
  }
  refresh();
  return { ok: true };
}

export type ScheduleResult =
  | { ok: true }
  | { ok: false; validation: PlanValidation }
  | { ok: false; stale: true; error: string }
  | { ok: false; error: string };

/** The plan's current check before scheduling (errors, warnings, ambiguous times); null when it can't be read. */
export async function validatePlan(
  planId: string,
): Promise<{ validation: PlanValidation; version: string | null } | null> {
  if (!uuid.test(planId)) return null;
  // GET carries the validation and the version the schedule call must match.
  const result = await sessionFetch<PlanDetails>(`/api/plans/${planId}`);
  if (!result.ok || !result.data.validation) return null;
  return {
    validation: result.data.validation,
    version: result.data.version ?? null,
  };
}

/**
 * Schedules the plan at the version the dialog showed: the warning keys the person acknowledged and a choice for each time
 * that happens twice. Anything new or unacknowledged comes back as the current validation; nothing changes then.
 */
export async function schedulePlan(
  planId: string,
  version: string | null,
  acknowledgedWarnings: string[],
  timeChoices: { itemId: string; field: string; choice: "earlier" | "later" }[],
): Promise<ScheduleResult> {
  if (!uuid.test(planId)) return { ok: false, error: "Plan not found." };
  const result = await sessionFetch<PlanDetails>(
    `/api/plans/${planId}/schedule`,
    {
      method: "POST",
      body: { acknowledgedWarnings, timeChoices },
      headers: { "If-Match": `"${version ?? ""}"` },
    },
  );
  if (result.ok) {
    refresh();
    return { ok: true };
  }
  if (result.status === 422 && result.problem)
    return {
      ok: false,
      validation: result.problem as unknown as PlanValidation,
    };
  if (result.status === 412 || result.status === 428)
    return {
      ok: false,
      stale: true,
      error: "This plan changed since you opened this. Check it again.",
    };
  return {
    ok: false,
    error: problemMessage(result, "Couldn't schedule the plan."),
  };
}

/** The owner's reminder choices for a plan; null when it can't be read. */
export async function getPlanReminders(
  planId: string,
): Promise<PlanReminders | null> {
  if (!uuid.test(planId)) return null;
  const result = await sessionFetch<PlanReminders>(
    `/api/plans/${planId}/reminders`,
  );
  return result.ok ? result.data : null;
}

/** Turns reminders on or off (lead minutes: 1440 the day before, 120 two hours before). */
export async function setPlanReminders(
  planId: string,
  leadMinutes: number[],
): Promise<
  { ok: true; reminders: PlanReminders } | { ok: false; error: string }
> {
  if (!uuid.test(planId)) return { ok: false, error: "Plan not found." };
  const result = await sessionFetch<PlanReminders>(
    `/api/plans/${planId}/reminders`,
    { method: "PUT", body: { leadMinutes } },
  );
  return result.ok
    ? { ok: true, reminders: result.data }
    : {
        ok: false,
        error: problemMessage(result, "Couldn't change reminders."),
      };
}
