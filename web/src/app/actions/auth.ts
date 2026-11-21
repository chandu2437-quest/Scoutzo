"use server";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { authCookie, sessionFetch, type Me } from "@/lib/api/session";
import { registerValuesFrom, validateRegister } from "@/lib/register-validation";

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

export type RegisterFormState = {
  error?: string;
  fieldErrors?: Record<string, string[]>;
  firstName?: string;
  lastName?: string;
  email?: string;
};

/** Creates the account: every field is checked here first (same rules as the form), then by the API. */
export async function register(_: RegisterFormState, form: FormData): Promise<RegisterFormState> {
  const values = registerValuesFrom(form);
  const kept = { firstName: values.firstName, lastName: values.lastName, email: values.email };
  const errors = validateRegister(values);
  if (Object.keys(errors).length > 0) {
    return { ...kept, fieldErrors: Object.fromEntries(Object.entries(errors).map(([field, message]) => [field, [message]])) };
  }

  const result = await sessionFetch<Me>("/api/auth/register", {
    method: "POST",
    body: { firstName: values.firstName.trim(), lastName: values.lastName.trim(), email: values.email.trim(), password: values.password },
  });
  if (!result.ok) {
    return {
      ...kept,
      fieldErrors: result.problem?.errors ?? undefined,
      error:
        result.status === 429 ? "Too many attempts from this device. Wait a minute and try again."
        : result.status === 400 ? undefined
        : "We couldn't create your account right now. Please try again.",
    };
  }
  // New accounts get a quick, skippable preferences step before going on.
  redirect(`/welcome?next=${encodeURIComponent(safeNext(form.get("next")))}`);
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

export type EmailFormState = { error?: string; fieldErrors?: Record<string, string[]>; done?: boolean; email?: string };

const tooManyAttempts = "Too many attempts from this device. Wait a minute and try again.";

/** "Forgot password": the API answers the same whether or not the account exists, and so does this. */
export async function requestPasswordReset(_: EmailFormState, form: FormData): Promise<EmailFormState> {
  const email = String(form.get("email") ?? "").trim();
  if (!email.includes("@")) return { email, fieldErrors: { email: ["Enter the email you signed up with."] } };
  const result = await sessionFetch("/api/auth/forgot-password", { method: "POST", body: { email } });
  if (!result.ok) return { email, error: result.status === 429 ? tooManyAttempts : "We couldn't send the email right now. Please try again." };
  return { email, done: true };
}

/** Sets a new password from the emailed link, then sends the visitor to sign in with it. */
export async function resetPassword(_: EmailFormState, form: FormData): Promise<EmailFormState> {
  const password = String(form.get("password") ?? "");
  if (password !== String(form.get("confirm") ?? "")) return { fieldErrors: { confirm: ["The passwords don't match."] } };
  const result = await sessionFetch("/api/auth/reset-password", {
    method: "POST",
    body: { userId: String(form.get("userId") ?? ""), token: String(form.get("token") ?? ""), password },
  });
  if (result.ok) redirect("/login?reset=1");
  if (result.status === 429) return { error: tooManyAttempts };
  const fieldErrors = result.problem?.errors ?? undefined;
  if (fieldErrors) return { fieldErrors };
  return {
    error: result.status === 400 ? "This link is invalid, already used or expired. Request a new one below." : "We couldn't change your password right now. Please try again.",
  };
}

/** Sends the confirmation email again (the API allows one a minute). */
export async function resendVerification(): Promise<EmailFormState> {
  const result = await sessionFetch("/api/users/me/verification-email", { method: "POST" });
  if (result.ok) return { done: true };
  return { error: result.status === 401 ? "Sign in again to resend the email." : result.status === 429 ? tooManyAttempts : "We couldn't send the email right now." };
}
