"use client";

import Link from "next/link";
import { useActionState } from "react";
import { register, signIn, type AuthFormState } from "@/app/actions/auth";

const inputClass =
  "h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none placeholder:text-muted focus:border-accent aria-[invalid=true]:border-danger";

/** Sign-in or registration form. Errors come back from the server action; nothing is validated only in the browser. */
export function AuthForm({ mode, next, notice }: { mode: "signin" | "register"; next: string; notice?: string }) {
  const [state, action, pending] = useActionState<AuthFormState, FormData>(mode === "signin" ? signIn : register, {});
  const errors = state.fieldErrors ?? {};
  const isRegister = mode === "register";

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

      {isRegister && (
        <Field label="Name" hint="Optional. Shown on your profile." errors={errors.displayName}>
          <input name="displayName" autoComplete="name" defaultValue={state.displayName} maxLength={64} className={inputClass} aria-invalid={!!errors.displayName} />
        </Field>
      )}
      <Field label="Email" errors={errors.email}>
        <input name="email" type="email" required autoComplete="email" defaultValue={state.email} className={inputClass} aria-invalid={!!errors.email} />
      </Field>
      <Field label="Password" hint={isRegister ? "At least 10 characters. A short phrase works well." : undefined} errors={errors.password}>
        <input
          name="password"
          type="password"
          required
          minLength={isRegister ? 10 : undefined}
          autoComplete={isRegister ? "new-password" : "current-password"}
          className={inputClass}
          aria-invalid={!!errors.password}
        />
      </Field>
      {!isRegister && (
        <p className="-mt-2 text-right text-sm">
          <Link href="/forgot-password" className="text-muted underline hover:text-accent">
            Forgot password?
          </Link>
        </p>
      )}
      {errors.account && <p className="text-sm text-danger">{errors.account.join(" ")}</p>}

      <button type="submit" disabled={pending} className="h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60">
        {pending ? "Please wait…" : isRegister ? "Create account" : "Sign in"}
      </button>

      <p className="text-center text-sm text-muted">
        {isRegister ? "Already have an account? " : "New to Scoutzo? "}
        <Link href={`${isRegister ? "/login" : "/register"}?next=${encodeURIComponent(next)}`} className="text-fg underline hover:text-accent">
          {isRegister ? "Sign in" : "Create an account"}
        </Link>
      </p>
    </form>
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
