"use client";

import { useActionState } from "react";
import { createPlanForm } from "@/app/actions/plans";

const input = "h-10 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent";

/** Start a plan from scratch: a title, an occasion and (optionally) a date. Opens the new plan. */
export function NewPlanForm({ occasions }: { occasions: { code: string; name: string }[] }) {
  const [state, action, pending] = useActionState(createPlanForm, {});
  return (
    <form action={action} className="flex flex-wrap items-end gap-2 rounded-xl border border-border bg-surface p-4">
      <label className="min-w-48 flex-1 space-y-1">
        <span className="text-xs text-muted">New plan</span>
        <input name="title" maxLength={120} placeholder="e.g. Saturday with friends" className={`${input} w-full`} />
      </label>
      <label className="space-y-1">
        <span className="text-xs text-muted">Occasion</span>
        <select name="occasion" defaultValue="" className={input}>
          <option value="">Any</option>
          {occasions.map((o) => (
            <option key={o.code} value={o.code}>
              {o.name}
            </option>
          ))}
        </select>
      </label>
      <label className="space-y-1">
        <span className="text-xs text-muted">Date (optional)</span>
        <input type="date" name="startDate" className={input} />
      </label>
      <button type="submit" disabled={pending} className="h-10 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60">
        {pending ? "Creating…" : "Create"}
      </button>
      {state.error && (
        <p role="alert" className="w-full text-sm text-danger">
          {state.error}
        </p>
      )}
    </form>
  );
}
