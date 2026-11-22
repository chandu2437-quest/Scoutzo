import "server-only";

import { apiGet, type Schemas } from "./client";
import { getCurrentUser, sessionFetch } from "./session";

export type PlanSummary = Schemas["PlanSummary"];
export type PlanDetails = Schemas["PlanDetails"];
export type PlanItemView = Schemas["PlanItemView"];
export type PlanStatus = Schemas["PlanStatus"];
export type PlanView = "all" | "upcoming" | "drafts" | "past";

/** The signed-in user's plans; empty when signed out. Personal data: never cached. */
export async function listPlans(
  view: PlanView = "all",
): Promise<PlanSummary[]> {
  if (!(await getCurrentUser())) return [];
  const result = await sessionFetch<PlanSummary[]>(`/api/plans?view=${view}`);
  return result.ok ? result.data : [];
}

export async function getPlan(id: string): Promise<PlanDetails | null> {
  const result = await sessionFetch<PlanDetails>(
    `/api/plans/${encodeURIComponent(id)}`,
  );
  return result.ok ? result.data : null;
}

export type SharedPlan = Schemas["SharedPlan"];

/** A plan shared by link (read-only, no personal details). Not cached: the owner can turn the link off any time. */
export async function getSharedPlan(token: string): Promise<SharedPlan | null> {
  // 43 characters (256-bit links) or 22 (links made before).
  if (!/^[A-Za-z0-9_-]{22}$|^[A-Za-z0-9_-]{43}$/.test(token)) return null;
  return apiGet<SharedPlan>(`/api/shared/plans/${token}`);
}
