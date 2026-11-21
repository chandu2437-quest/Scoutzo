"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useId, useRef, useState, useTransition } from "react";
import { addToPlan, type PlanAddable } from "@/app/actions/plans";
import { formatDateRange } from "@/lib/plan-format";
import { CalendarIcon, ChevronDown } from "./icons";
import { useDismiss } from "./use-dismiss";

type PlanOption = { id: string; title: string; status: string; startDate: string | null; endDate: string | null };

const buttonClass = "inline-flex h-8 items-center gap-1.5 rounded-lg border border-border px-3 text-[13px] font-semibold transition hover:border-accent disabled:opacity-60";

/**
 * "Add to plan" for an idea or a title: pick one of the viewer's draft/upcoming plans, or start a new one
 * (for `occasion` when known). Signed-out viewers are sent to sign in first.
 */
export function AddToPlan({
  item,
  occasion,
  returnTo,
  plans,
  openUp = false,
}: {
  item: PlanAddable;
  occasion?: string | null;
  returnTo: string;
  /** Null when signed out. */
  plans: PlanOption[] | null;
  /** Open the menu above the button (e.g. at the bottom of a dialog, where below would be cut off). */
  openUp?: boolean;
}) {
  const router = useRouter();
  const [open, setOpen] = useState(false);
  const [pending, startTransition] = useTransition();
  const [result, setResult] = useState<{ planId: string; planTitle: string } | { error: string } | null>(null);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const menuId = useId();
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);

  if (plans === null) {
    return (
      <Link href={`/login?next=${encodeURIComponent(returnTo)}`} className={buttonClass}>
        <CalendarIcon className="size-4" />
        Add to plan
      </Link>
    );
  }

  const add = (planId: string) => {
    setOpen(false);
    startTransition(async () => {
      const outcome = await addToPlan(planId, item, occasion);
      if (outcome.ok) setResult({ planId: outcome.planId, planTitle: outcome.planTitle });
      else if (outcome.signedOut) router.push(`/login?next=${encodeURIComponent(returnTo)}`);
      else setResult({ error: outcome.error });
    });
  };

  return (
    <div ref={rootRef} className="relative inline-block">
      <button
        ref={buttonRef}
        type="button"
        disabled={pending}
        aria-expanded={open}
        aria-controls={menuId}
        onClick={() => setOpen((o) => !o)}
        className={buttonClass}
      >
        <CalendarIcon className="size-4" />
        {pending ? "Adding…" : "Add to plan"}
        <ChevronDown className="size-4" />
      </button>

      {open && (
        <div id={menuId} className={`absolute left-0 z-30 w-72 ${openUp ? "bottom-full mb-2" : "mt-2"} animate-[menu-in_120ms_ease-out] rounded-xl border border-border bg-surface p-1.5 shadow-2xl motion-reduce:animate-none`}>
          <p className="px-3 pt-2 pb-1 text-xs text-muted">Add to…</p>
          <ul>
            <li>
              <button type="button" onClick={() => add("new")} className="w-full rounded-lg px-3 py-2 text-left text-sm font-medium text-accent hover:bg-surface-2">
                + New plan
              </button>
            </li>
            {plans.map((p) => (
              <li key={p.id}>
                <button type="button" onClick={() => add(p.id)} className="flex w-full items-baseline justify-between gap-3 rounded-lg px-3 py-2 text-left text-sm hover:bg-surface-2">
                  <span className="truncate">{p.title}</span>
                  <span className="shrink-0 text-xs text-muted">{formatDateRange(p.startDate, p.endDate) ?? "No date yet"}</span>
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}

      {result && "planId" in result && (
        <p role="status" className="mt-2 text-sm">
          Added to{" "}
          <Link href={`/plans/${result.planId}`} className="font-medium text-accent hover:underline">
            {result.planTitle}
          </Link>
        </p>
      )}
      {result && "error" in result && (
        <p role="alert" className="mt-2 text-sm text-danger">
          {result.error}
        </p>
      )}
    </div>
  );
}
