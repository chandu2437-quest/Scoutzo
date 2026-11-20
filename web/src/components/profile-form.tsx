"use client";

import { useActionState } from "react";
import { updateDisplayName, type AuthFormState } from "@/app/actions/auth";

export function ProfileForm({ displayName }: { displayName: string }) {
  const [state, action, pending] = useActionState<AuthFormState, FormData>(updateDisplayName, { displayName });
  return (
    <form action={action} className="space-y-1.5">
      <label htmlFor="displayName" className="text-sm font-medium">
        Display name
      </label>
      <div className="flex gap-2">
        <input
          id="displayName"
          name="displayName"
          defaultValue={state.displayName}
          key={state.displayName}
          maxLength={64}
          required
          className="h-10 min-w-0 flex-1 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
        />
        <button type="submit" disabled={pending} className="h-10 rounded-lg border border-border px-4 text-sm hover:border-accent disabled:opacity-60">
          {pending ? "Saving…" : "Save"}
        </button>
      </div>
      {(state.fieldErrors?.displayName ?? (state.error ? [state.error] : [])).map((e) => (
        <p key={e} className="text-xs text-danger">
          {e}
        </p>
      ))}
    </form>
  );
}
