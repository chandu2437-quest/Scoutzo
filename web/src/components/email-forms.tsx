"use client";

import Link from "next/link";
import { useActionState, useState } from "react";
import { requestPasswordReset, resendVerification, resetPassword, type EmailFormState } from "@/app/actions/auth";
import { passwordMinLength } from "@/lib/password-rules";
import { PasswordStrength } from "./password-strength";

const inputClass =
  "h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none placeholder:text-muted focus:border-accent aria-[invalid=true]:border-danger";
const submitClass = "h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60";

/** "Forgot password": asks for the email, then says a link is on its way (without revealing whether the account exists). */
export function ForgotPasswordForm() {
  const [state, action, pending] = useActionState<EmailFormState, FormData>(requestPasswordReset, {});

  if (state.done) {
    return (
      <div className="space-y-3 text-sm" role="status">
        <p>
          If an account uses <strong className="break-all">{state.email}</strong>, a link to choose a new password is on its way. It works for 2 hours.
        </p>
        <p className="text-muted">Nothing after a few minutes? Check your spam folder, or try again in a minute.</p>
        <Link href="/login" className="inline-block text-fg underline hover:text-accent">
          Back to sign in
        </Link>
      </div>
    );
  }

  return (
    <form action={action} className="space-y-4" noValidate>
      <ErrorAlert message={state.error} />
      <Field label="Email" errors={state.fieldErrors?.email}>
        <input name="email" type="email" required autoComplete="email" defaultValue={state.email} className={inputClass} aria-invalid={!!state.fieldErrors?.email} />
      </Field>
      <button type="submit" disabled={pending} className={submitClass}>
        {pending ? "Sending…" : "Email me a reset link"}
      </button>
      <p className="text-center text-sm text-muted">
        Remembered it?{" "}
        <Link href="/login" className="text-fg underline hover:text-accent">
          Sign in
        </Link>
      </p>
    </form>
  );
}

/** New password from an emailed link. On success the server action redirects to sign in. */
export function ResetPasswordForm({ userId, token }: { userId: string; token: string }) {
  const [state, action, pending] = useActionState<EmailFormState, FormData>(resetPassword, {});
  const errors = state.fieldErrors ?? {};
  // React clears the form after each submit, so the bar follows the latest result too.
  const [typed, setTyped] = useState<{ for: EmailFormState; password: string }>({ for: state, password: "" });
  const password = typed.for === state ? typed.password : "";

  return (
    <form action={action} className="space-y-4" noValidate>
      <input type="hidden" name="userId" value={userId} />
      <input type="hidden" name="token" value={token} />
      <ErrorAlert message={state.error} />
      {state.error && (
        <Link href="/forgot-password" className="block text-sm text-fg underline hover:text-accent">
          Request a new link
        </Link>
      )}
      <Field label="New password" errors={errors.password}>
        <input
          name="password"
          type="password"
          required
          minLength={passwordMinLength}
          autoComplete="new-password"
          onChange={(e) => setTyped({ for: state, password: e.target.value })}
          aria-describedby="new-password-strength"
          className={inputClass}
          aria-invalid={!!errors.password}
        />
      </Field>
      <PasswordStrength password={password} id="new-password-strength" />
      <Field label="Confirm new password" errors={errors.confirm}>
        <input name="confirm" type="password" required minLength={passwordMinLength} autoComplete="new-password" className={inputClass} aria-invalid={!!errors.confirm} />
      </Field>
      <button type="submit" disabled={pending} className={submitClass}>
        {pending ? "Saving…" : "Set new password"}
      </button>
    </form>
  );
}

/** "Resend the email" for a signed-in visitor whose address isn't confirmed yet. */
export function ResendVerificationButton({ className = "" }: { className?: string }) {
  const [state, action, pending] = useActionState<EmailFormState>(resendVerification, {});

  if (state.done) return <span className={`text-sm text-muted ${className}`}>Sent. Check your inbox.</span>;
  return (
    <form action={action} className={`inline ${className}`}>
      <button type="submit" disabled={pending} className="text-sm font-medium underline hover:text-accent disabled:opacity-60">
        {pending ? "Sending…" : "Resend email"}
      </button>
      {state.error && <span className="ml-2 text-sm text-danger">{state.error}</span>}
    </form>
  );
}

function ErrorAlert({ message }: { message?: string }) {
  if (!message) return null;
  return (
    <p role="alert" className="rounded-lg bg-danger/10 px-3 py-2 text-sm text-danger">
      {message}
    </p>
  );
}

function Field({ label, hint, errors, children }: { label: string; hint?: string; errors?: string[]; children: React.ReactNode }) {
  return (
    <label className="block space-y-1.5">
      <span className="text-sm font-medium">{label}</span>
      {children}
      {errors?.length ? <span className="block text-xs text-danger">{errors.join(" ")}</span> : hint && <span className="block text-xs text-muted">{hint}</span>}
    </label>
  );
}
