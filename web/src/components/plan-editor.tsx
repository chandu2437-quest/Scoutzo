"use client";

import { useActionState, useState, useTransition } from "react";
import {
  addCustomItemForm,
  deletePlan,
  moveItem,
  removeItem,
  setPlanStatus,
  updateItemForm,
  updatePlanForm,
  type PlanFormResult,
} from "@/app/actions/plans";
import { formatDay } from "@/lib/plan-format";

const input = "h-10 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent";
const primary = "h-10 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60";
const secondary = "h-10 rounded-lg border border-border px-4 text-sm hover:border-accent disabled:opacity-60";

function Message({ state }: { state: PlanFormResult }) {
  if (state.error) {
    return (
      <p role="alert" className="text-sm text-danger">
        {state.error}
      </p>
    );
  }
  return null;
}

/** Title, dates, budget and notes. */
export function PlanDetailsForm({
  plan,
}: {
  plan: {
    id: string;
    title: string;
    startDate: string | null;
    endDate: string | null;
    startTime: string | null;
    endTime: string | null;
    area: string | null;
    budgetAmount: number | null;
    currency: string | null;
    notes: string | null;
  };
}) {
  const [state, action, pending] = useActionState(updatePlanForm.bind(null, plan.id), {});
  return (
    <form action={action} className="grid gap-3 sm:grid-cols-2">
      <input type="hidden" name="title" value={plan.title} />
      <label className="space-y-1">
        <span className="text-xs font-medium text-muted">Date</span>
        <input type="date" name="startDate" defaultValue={plan.startDate ?? ""} className={`${input} w-full`} />
      </label>
      <label className="space-y-1">
        <span className="text-xs font-medium text-muted">Until (for multi-day plans)</span>
        <input type="date" name="endDate" defaultValue={plan.endDate && plan.endDate !== plan.startDate ? plan.endDate : ""} className={`${input} w-full`} />
      </label>
      <label className="space-y-1">
        <span className="text-xs font-medium text-muted">Starts at</span>
        <input type="time" name="startTime" defaultValue={plan.startTime?.slice(0, 5) ?? ""} className={`${input} w-full`} />
      </label>
      <label className="space-y-1">
        <span className="text-xs font-medium text-muted">Ends at</span>
        <input type="time" name="endTime" defaultValue={plan.endTime?.slice(0, 5) ?? ""} className={`${input} w-full`} />
      </label>
      <label className="space-y-1">
        <span className="text-xs font-medium text-muted">Where (area)</span>
        <input name="area" defaultValue={plan.area ?? ""} maxLength={100} placeholder="e.g. Gachibowli" className={`${input} w-full`} />
      </label>
      <label className="space-y-1">
        <span className="text-xs font-medium text-muted">Budget{plan.currency ? ` (${plan.currency})` : ""}</span>
        <input type="number" name="budget" min={0} step="0.01" inputMode="decimal" defaultValue={plan.budgetAmount ?? ""} className={`${input} w-full`} />
      </label>
      <label className="space-y-1 sm:col-span-2">
        <span className="text-xs font-medium text-muted">Notes</span>
        <textarea name="notes" defaultValue={plan.notes ?? ""} maxLength={1000} rows={2} className={`${input} h-auto w-full py-2`} />
      </label>
      <div className="flex items-center gap-3 sm:col-span-2">
        <button type="submit" disabled={pending} className={primary}>
          {pending ? "Saving…" : "Save details"}
        </button>
        {state.ok && !pending && <span className="text-sm text-muted">Saved</span>}
        <Message state={state} />
      </div>
    </form>
  );
}

/** Lifecycle buttons that fit the current status, plus delete. */
export function PlanStatusActions({ planId, status, hasDate }: { planId: string; status: string; hasDate: boolean }) {
  const [pending, start] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const set = (next: "draft" | "scheduled" | "completed" | "cancelled") =>
    start(async () => setError((await setPlanStatus(planId, next)).error ?? null));

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap gap-2">
        {status === "draft" && (
          <button type="button" disabled={pending || !hasDate} onClick={() => set("scheduled")} className={primary} title={hasDate ? undefined : "Pick a date first"}>
            Schedule it
          </button>
        )}
        {status === "scheduled" && (
          <>
            <button type="button" disabled={pending} onClick={() => set("completed")} className={primary}>
              Mark as done
            </button>
            <button type="button" disabled={pending} onClick={() => set("draft")} className={secondary}>
              Back to draft
            </button>
          </>
        )}
        {(status === "completed" || status === "cancelled") && (
          <button type="button" disabled={pending} onClick={() => set("draft")} className={secondary}>
            Plan it again
          </button>
        )}
        {status !== "cancelled" && status !== "completed" && (
          <button type="button" disabled={pending} onClick={() => set("cancelled")} className={secondary}>
            Cancel plan
          </button>
        )}
        <button
          type="button"
          disabled={pending}
          onClick={() => {
            if (confirm("Delete this plan and everything in it?")) start(() => deletePlan(planId));
          }}
          className={`${secondary} text-danger`}
        >
          Delete
        </button>
      </div>
      {!hasDate && status === "draft" && <p className="text-xs text-muted">Pick a date (or give an item a time) to schedule it.</p>}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}

type ItemProps = {
  planId: string;
  item: {
    id: string;
    itemType: string;
    title: string;
    startsAt: string | null;
    endsAt: string | null;
    estimatedCost: number | null;
    notes: string | null;
    costBasis?: string;
    quantity?: number | null;
    durationMinutes?: number | null;
  };
  /** The plan's dates (yyyy-MM-dd); null when undated, then any date can be picked. */
  dates: string[] | null;
  currency: string | null;
  first: boolean;
  last: boolean;
};

/** One step: time, estimated cost, notes, and moving/removing it. */
export function PlanItemEditor({ planId, item, dates, currency, first, last }: ItemProps) {
  const [state, action, pending] = useActionState(updateItemForm.bind(null, planId, item.id), {});
  const [busy, start] = useTransition();
  const date = item.startsAt?.slice(0, 10) ?? dates?.[0] ?? "";

  return (
    <div className="space-y-3">
      <form action={action} className="flex flex-wrap items-end gap-2">
        {item.itemType === "custom" && (
          <label className="min-w-48 flex-1 space-y-1">
            <span className="text-xs text-muted">What</span>
            <input name="title" defaultValue={item.title} required maxLength={120} className={`${input} w-full`} />
          </label>
        )}
        <label className="space-y-1">
          <span className="text-xs text-muted">Day</span>
          {dates && dates.length > 0 ? (
            <select name="startDate" defaultValue={date} className={input}>
              {dates.map((d) => (
                <option key={d} value={d}>
                  {formatDay(d)}
                </option>
              ))}
            </select>
          ) : (
            <input type="date" name="startDate" defaultValue={date} className={input} />
          )}
        </label>
        <label className="space-y-1">
          <span className="text-xs text-muted">From</span>
          <input type="time" name="startTime" defaultValue={item.startsAt?.slice(11, 16) ?? ""} className={input} />
        </label>
        <label className="space-y-1">
          <span className="text-xs text-muted">To</span>
          <input type="time" name="endTime" defaultValue={item.endsAt?.slice(11, 16) ?? ""} className={input} />
        </label>
        <label className="space-y-1">
          <span className="text-xs text-muted">
            Est. cost{currency ? ` (${currency})` : ""}
            {item.costBasis === "perPerson" ? " per person" : ""}
          </span>
          {/* Set in the builder; this form keeps them as they are. */}
          <input type="hidden" name="costBasis" value={item.costBasis ?? "group"} />
          <input type="hidden" name="quantity" value={item.quantity ?? ""} />
          <input type="hidden" name="durationMinutes" value={item.durationMinutes ?? ""} />
          <input type="number" name="cost" min={0} step="0.01" inputMode="decimal" defaultValue={item.estimatedCost ?? ""} className={`${input} w-28`} />
        </label>
        <label className="min-w-40 flex-1 space-y-1">
          <span className="text-xs text-muted">Notes</span>
          <input name="notes" defaultValue={item.notes ?? ""} maxLength={1000} className={`${input} w-full`} />
        </label>
        <button type="submit" disabled={pending} className={secondary}>
          {pending ? "Saving…" : "Save"}
        </button>
      </form>
      <div className="flex flex-wrap items-center gap-3 text-xs">
        <button type="button" disabled={busy || first} onClick={() => start(async () => void (await moveItem(planId, item.id, -1)))} className="text-muted hover:text-accent disabled:opacity-40">
          ↑ Move up
        </button>
        <button type="button" disabled={busy || last} onClick={() => start(async () => void (await moveItem(planId, item.id, 1)))} className="text-muted hover:text-accent disabled:opacity-40">
          ↓ Move down
        </button>
        <button type="button" disabled={busy} onClick={() => start(() => removeItem(planId, item.id))} className="text-muted hover:text-danger">
          Remove
        </button>
        {state.ok && !pending && <span className="text-muted">Saved</span>}
        <Message state={state} />
      </div>
    </div>
  );
}

/** "Add your own" step, e.g. "Pick up friends" at 6:30 pm. */
export function AddCustomItem({ planId, dates }: { planId: string; dates: string[] | null }) {
  const [state, action, pending] = useActionState(addCustomItemForm.bind(null, planId), {});
  return (
    <form action={action} className="flex flex-wrap items-end gap-2">
      <label className="min-w-48 flex-1 space-y-1">
        <span className="text-xs text-muted">Add your own step</span>
        <input name="title" required maxLength={120} placeholder="e.g. Pick up friends" className={`${input} w-full`} />
      </label>
      {dates && dates.length > 0 ? (
        <select name="startDate" defaultValue={dates[0]} className={input} aria-label="Day">
          {dates.map((d) => (
            <option key={d} value={d}>
              {formatDay(d)}
            </option>
          ))}
        </select>
      ) : (
        <input type="date" name="startDate" className={input} aria-label="Day" />
      )}
      <input type="time" name="startTime" className={input} aria-label="Time" />
      <button type="submit" disabled={pending} className={primary}>
        Add
      </button>
      <Message state={state} />
    </form>
  );
}
