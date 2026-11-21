"use client";

import Link from "next/link";
import { useActionState, useId, useState } from "react";
import { register, type RegisterFormState } from "@/app/actions/auth";
import { PasswordStrength } from "./password-strength";
import {
  nameMaxLength,
  passwordMinLength,
  registerFields,
  registerValuesFrom,
  validateRegister,
  validateRegisterField,
  type RegisterErrors,
  type RegisterField,
} from "@/lib/register-validation";

const inputClass =
  "h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none placeholder:text-muted focus:border-accent aria-[invalid=true]:border-danger";

/**
 * Sign-up: first name, last name, email, password, confirm password, all required.
 * Errors show as you leave a field and on submit (nothing is sent while something is wrong); the server action and the
 * API check everything again. Browser checks belong to the server result they follow, so a new result clears them.
 */
export function RegisterForm({ next }: { next: string }) {
  const [state, action, pending] = useActionState<RegisterFormState, FormData>(register, {});
  const [client, setClient] = useState<{ for: RegisterFormState; errors: RegisterErrors }>({ for: state, errors: {} });
  const clientErrors = client.for === state ? client.errors : {};
  // The typed password, for the strength bar. React clears the form after each submit, so this follows the result too.
  const [typed, setTyped] = useState<{ for: RegisterFormState; password: string }>({ for: state, password: "" });
  const password = typed.for === state ? typed.password : "";

  const errorFor = (field: RegisterField): string | undefined =>
    field in clientErrors ? clientErrors[field] : state.fieldErrors?.[field]?.[0];

  function check(form: HTMLFormElement, fields: RegisterField[]) {
    const values = registerValuesFrom(form);
    setClient((current) => {
      const errors = { ...(current.for === state ? current.errors : {}) };
      for (const field of fields) errors[field] = validateRegisterField(field, values);
      return { for: state, errors };
    });
  }

  function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    const form = event.currentTarget;
    const errors = validateRegister(registerValuesFrom(form));
    if (Object.keys(errors).length === 0) return; // valid: the action runs
    event.preventDefault();
    setClient({ for: state, errors: Object.fromEntries(registerFields.map((f) => [f, errors[f]])) });
    const first = registerFields.find((f) => errors[f]);
    if (first) (form.elements.namedItem(first) as HTMLInputElement | null)?.focus();
  }

  /** Leaving a field checks it (an empty, untouched field stays quiet until submit). */
  function onBlur(event: React.FocusEvent<HTMLFormElement>) {
    const input: EventTarget = event.target;
    if (!(input instanceof HTMLInputElement)) return;
    const field = input.name as RegisterField;
    if (!registerFields.includes(field)) return;
    if (input.value === "" && !errorFor(field)) return;
    check(event.currentTarget, field === "password" && hasValue(event.currentTarget, "confirmPassword") ? ["password", "confirmPassword"] : [field]);
  }

  /** While a field shows an error, re-check it as you type so the message goes away once it's fixed. */
  function onChange(event: React.ChangeEvent<HTMLFormElement>) {
    const input: EventTarget = event.target;
    if (!(input instanceof HTMLInputElement)) return;
    const field = input.name as RegisterField;
    if (!registerFields.includes(field)) return;
    if (field === "password") setTyped({ for: state, password: input.value });
    const recheck = [field, ...(field === "password" && errorFor("confirmPassword") ? (["confirmPassword"] as const) : [])];
    if (recheck.some((f) => errorFor(f))) check(event.currentTarget, recheck);
  }

  return (
    <form action={action} onSubmit={onSubmit} onBlur={onBlur} onChange={onChange} className="space-y-4" noValidate>
      <input type="hidden" name="next" value={next} />
      <p className="text-xs text-muted">All fields are required.</p>
      {state.error && (
        <p role="alert" className="rounded-lg bg-danger/10 px-3 py-2 text-sm text-danger">
          {state.error}
        </p>
      )}

      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="First name" error={errorFor("firstName")}>
          {(props) => <input {...props} name="firstName" autoComplete="given-name" maxLength={nameMaxLength} defaultValue={state.firstName} className={inputClass} />}
        </Field>
        <Field label="Last name" error={errorFor("lastName")}>
          {(props) => <input {...props} name="lastName" autoComplete="family-name" maxLength={nameMaxLength} defaultValue={state.lastName} className={inputClass} />}
        </Field>
      </div>
      <Field label="Email" error={errorFor("email")}>
        {(props) => <input {...props} name="email" type="email" autoComplete="email" inputMode="email" defaultValue={state.email} className={inputClass} />}
      </Field>
      <Field label="Password" error={errorFor("password")} describedBy="password-strength">
        {(props) => <input {...props} name="password" type="password" autoComplete="new-password" minLength={passwordMinLength} className={inputClass} />}
      </Field>
      <PasswordStrength password={password} id="password-strength" />
      <Field label="Confirm password" error={errorFor("confirmPassword")}>
        {(props) => <input {...props} name="confirmPassword" type="password" autoComplete="new-password" className={inputClass} />}
      </Field>
      {state.fieldErrors?.account && <p className="text-sm text-danger">{state.fieldErrors.account.join(" ")}</p>}

      <button type="submit" disabled={pending} className="h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60">
        {pending ? "Creating your account…" : "Create account"}
      </button>

      <p className="text-center text-sm text-muted">
        Already have an account?{" "}
        <Link href={`/login?next=${encodeURIComponent(next)}`} className="text-fg underline hover:text-accent">
          Sign in
        </Link>
      </p>
    </form>
  );
}

function hasValue(form: HTMLFormElement, name: RegisterField) {
  return ((form.elements.namedItem(name) as HTMLInputElement | null)?.value ?? "") !== "";
}

type InputProps = { id: string; required: true; "aria-required": true; "aria-invalid": boolean; "aria-describedby"?: string };

/** A labelled input with its hint or error, wired for screen readers. */
function Field({
  label,
  hint,
  error,
  describedBy,
  children,
}: {
  label: string;
  hint?: string;
  error?: string;
  /** Another element that describes the input too (e.g. the password checklist). */
  describedBy?: string;
  children: (props: InputProps) => React.ReactNode;
}) {
  const id = useId();
  const noteId = `${id}-note`;
  const described = [error || hint ? noteId : null, describedBy].filter(Boolean).join(" ") || undefined;
  return (
    <div className="space-y-1.5">
      <label htmlFor={id} className="block text-sm font-medium">
        {label}
      </label>
      {children({ id, required: true, "aria-required": true, "aria-invalid": !!error, "aria-describedby": described })}
      {error ? (
        <p id={noteId} className="text-xs text-danger">
          {error}
        </p>
      ) : (
        hint && (
          <p id={noteId} className="text-xs text-muted">
            {hint}
          </p>
        )
      )}
    </div>
  );
}
