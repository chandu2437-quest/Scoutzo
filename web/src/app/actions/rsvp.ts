"use server";

import { refresh } from "next/cache";
import type { Schemas } from "@/lib/api/client";
import { problemMessage, sessionFetch } from "@/lib/api/session";

export type PlanPeople = Schemas["PlanPeople"];
export type InvitationLink = Schemas["InvitationLink"];
export type InviteView = Schemas["InviteView"];

const uuid = /^[0-9a-f-]{36}$/i;
const token = /^[A-Za-z0-9_-]{43}$/;
type Result<T> = { ok: true; data: T } | { ok: false; error: string };

async function call<T>(
  path: string,
  init: { method: string; body?: unknown },
  fallback: string,
): Promise<Result<T>> {
  const result = await sessionFetch<T>(path, init);
  if (!result.ok) return { ok: false, error: problemMessage(result, fallback) };
  refresh();
  return { ok: true, data: result.data };
}

/** Invites a guest by name; returns their personal link token (shown once). */
export async function addInvite(
  planId: string,
  name: string,
): Promise<Result<InvitationLink>> {
  if (!uuid.test(planId)) return { ok: false, error: "Couldn't invite them." };
  return call(
    `/api/plans/${planId}/invitations`,
    { method: "POST", body: { name: name.slice(0, 50) } },
    "Couldn't invite them.",
  );
}

/** A new personal link for a guest (their old one stops working). */
export async function newInviteLink(
  planId: string,
  invitationId: string,
): Promise<Result<InvitationLink>> {
  if (!uuid.test(planId) || !uuid.test(invitationId))
    return { ok: false, error: "Couldn't make a link." };
  return call(
    `/api/plans/${planId}/invitations/${invitationId}/link`,
    { method: "POST" },
    "Couldn't make a link.",
  );
}

export async function removeInvite(
  planId: string,
  invitationId: string,
): Promise<Result<null>> {
  if (!uuid.test(planId) || !uuid.test(invitationId))
    return { ok: false, error: "Couldn't remove them." };
  return call(
    `/api/plans/${planId}/invitations/${invitationId}`,
    { method: "DELETE" },
    "Couldn't remove them.",
  );
}

export async function decideExtras(
  planId: string,
  invitationId: string,
  approve: boolean,
): Promise<Result<PlanPeople>> {
  if (!uuid.test(planId) || !uuid.test(invitationId))
    return { ok: false, error: "Couldn't update that." };
  return call(
    `/api/plans/${planId}/invitations/${invitationId}/extras`,
    { method: "POST", body: { approve } },
    "Couldn't update that.",
  );
}

export async function updateRsvpSettings(
  planId: string,
  settings: {
    allowExtras: boolean;
    maxExtras: number;
    capacity: number | null;
    requireApproval: boolean;
    deadline: string | null;
  },
): Promise<Result<PlanPeople>> {
  if (!uuid.test(planId))
    return { ok: false, error: "Couldn't save the settings." };
  return call(
    `/api/plans/${planId}/rsvp-settings`,
    {
      method: "PUT",
      body: {
        allowExtras: settings.allowExtras,
        maxExtras: settings.maxExtras,
        capacity: settings.capacity,
        clearCapacity: settings.capacity === null,
        requireApproval: settings.requireApproval,
        deadline: settings.deadline ? `${settings.deadline}:00` : null,
        clearDeadline: !settings.deadline,
      },
    },
    "Couldn't save the settings.",
  );
}

/** A guest's answer through their personal link (no account). */
export async function respondToInvite(
  invite: string,
  answer: {
    status: "going" | "maybe" | "declined";
    name: string;
    extras: number;
    note: string;
  },
): Promise<Result<InviteView>> {
  if (!token.test(invite))
    return { ok: false, error: "This invite is no longer available." };
  return call(
    `/api/invites/${invite}/rsvp`,
    {
      method: "PUT",
      body: {
        status: answer.status,
        name: answer.name.trim() || null,
        extras: answer.extras,
        note: answer.note.slice(0, 500),
      },
    },
    "Couldn't save your answer.",
  );
}
