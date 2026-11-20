"use server";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { authCookie, sessionFetch, type Me } from "@/lib/api/session";

export type AuthFormState = { error?: string; fieldErrors?: Record<string, string[]>; email?: string; displayName?: string };

/** Only same-site paths, so a crafted ?next= can't send people to another site after signing in. */
function safeNext(value: FormDataEntryValue | null): string {
  const next = typeof value === "string" ? value : "";
  return next.startsWith("/") && !next.startsWith("//") && !next.startsWith("/\\") ? next : "/";
}

export async function signIn(_: AuthFormState, form: FormData): Promise<AuthFormState> {
  const email = String(form.get("email") ?? "");
  const result = await sessionFetch<Me>("/api/auth/login", { method: "POST", body: { email, password: String(form.get("password") ?? "") } });
  if (!result.ok) {
    return {
      email,
      error:
        result.status === 423 ? "Too many attempts. Your account is locked for 15 minutes."
        : result.status === 429 ? "Too many attempts from this device. Wait a minute and try again."
        : result.status === 401 ? "Incorrect email or password."
        : "We couldn't sign you in right now. Please try again.",
    };
  }
  redirect(safeNext(form.get("next")));
}

export async function register(_: AuthFormState, form: FormData): Promise<AuthFormState> {
  const email = String(form.get("email") ?? "");
  const displayName = String(form.get("displayName") ?? "");
  const result = await sessionFetch<Me>("/api/auth/register", {
    method: "POST",
    body: { email, password: String(form.get("password") ?? ""), displayName: displayName || undefined },
  });
  if (!result.ok) {
    return {
      email,
      displayName,
      fieldErrors: result.problem?.errors ?? undefined,
      error: result.status === 429 ? "Too many attempts from this device. Wait a minute and try again." : result.status === 400 ? undefined : "We couldn't create your account right now.",
    };
  }
  redirect(safeNext(form.get("next")));
}

export async function signOut() {
  await sessionFetch("/api/auth/logout", { method: "POST" });
  (await cookies()).delete(authCookie);
  redirect("/");
}

export async function updateDisplayName(_: AuthFormState, form: FormData): Promise<AuthFormState> {
  const displayName = String(form.get("displayName") ?? "");
  const result = await sessionFetch<Me>("/api/users/me", { method: "PATCH", body: { displayName } });
  if (result.ok) return { displayName: result.data.displayName };
  const fieldErrors = result.problem?.errors ?? undefined;
  return { displayName, fieldErrors, error: fieldErrors ? undefined : "Couldn't save your name." };
}
