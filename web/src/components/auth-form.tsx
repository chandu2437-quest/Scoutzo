"use client";

import Link from "next/link";
import { useActionState } from "react";
import { signIn, type AuthFormState } from "@/app/actions/auth";

const inputClass =
  "h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none placeholder:text-muted focus:border-accent aria-[invalid=true]:border-danger";

/** Sign-in form (sign-up is RegisterForm). Errors come back from the server action. */
export function AuthForm({ next, notice }: { next: string; notice?: string }) {
  const [state, action, pending] = useActionState<AuthFormState, FormData>(signIn, {});
  const errors = state.fieldErrors ?? {};

  return (
    <form action={action} className="space-y-4" noValidate>
      <input type="hidden" name="next" value={next} />
      {notice && !state.error && (
        <p role="status" className="rounded-lg bg-accent/10 px-3 py-2 text-sm">
          {notice}
        </p>
      )}
      {state.error && (
        <p role="alert" className="rounded-lg bg-danger/10 px-3 py-2 text-sm text-danger">
          {state.error}
        </p>
      )}

      <Field label="Email" errors={errors.email}>
        <input name="email" type="email" required autoComplete="email" defaultValue={state.email} className={inputClass} aria-invalid={!!errors.email} />
      </Field>
      <Field label="Password" errors={errors.password}>
        <input name="password" type="password" required autoComplete="current-password" className={inputClass} aria-invalid={!!errors.password} />
      </Field>
      <p className="-mt-2 text-right text-sm">
        <Link href="/forgot-password" className="text-muted underline hover:text-accent">
          Forgot password?
        </Link>
      </p>

      <button type="submit" disabled={pending} className="h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60">
        {pending ? "Please wait…" : "Sign in"}
      </button>

      <p className="text-center text-sm text-muted">
        New to Scoutzo?{" "}
        <Link href={`/register?next=${encodeURIComponent(next)}`} className="text-fg underline hover:text-accent">
          Create an account
        </Link>
      </p>
    </form>
  );
}

function Field({ label, errors, children }: { label: string; errors?: string[]; children: React.ReactNode }) {
  return (
    <label className="block space-y-1.5">
      <span className="text-sm font-medium">{label}</span>
      {children}
      {errors?.length ? <span className="block text-xs text-danger">{errors.join(" ")}</span> : null}
    </label>
  );
}
