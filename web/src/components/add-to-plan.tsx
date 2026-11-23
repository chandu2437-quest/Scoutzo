"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useId, useRef, useState, useTransition } from "react";
import {
  addToPlan,
  planSteps,
  type PlanAddable,
  type PlanStep,
} from "@/app/actions/plans";
import { formatDateRange, formatDay, formatTime } from "@/lib/plan-format";
import { CalendarIcon, ChevronDown } from "./icons";
import { useDismiss } from "./use-dismiss";

export type PlanOption = {
  id: string;
  title: string;
  status: string;
  startDate: string | null;
  endDate: string | null;
};

const buttonClass =
  "inline-flex h-8 items-center gap-1.5 rounded-lg border border-border px-3 text-[13px] font-semibold transition hover:border-accent disabled:opacity-60";

/**
 * "Add to plan" for an idea, a title or a place: pick one of the viewer's draft/upcoming plans, or start a new one
 * (for `occasion` when known). A place then asks where it goes: as the place of an existing step (e.g. "Brunch at the
 * market"), or as a new step. Signed-out viewers are sent to sign in first.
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
  const [result, setResult] = useState<
    { planId: string; planTitle: string } | { error: string } | null
  >(null);
  // A place, after picking a plan: that plan's steps, to choose where it goes.
  const [choosing, setChoosing] = useState<
    { planId: string; planTitle: string; steps: PlanStep[] } | "loading" | null
  >(null);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const menuId = useId();
  const close = useCallback(() => {
    setOpen(false);
    setChoosing(null);
  }, []);
  useDismiss(open, close, rootRef, buttonRef);

  if (plans === null) {
    return (
      <Link
        href={`/login?next=${encodeURIComponent(returnTo)}`}
        className={buttonClass}
      >
        <CalendarIcon className="size-4" />
        Add to plan
      </Link>
    );
  }

  const pickPlan = (planId: string, planTitle: string) => {
    if (item.type !== "place" || planId === "new") {
      add(planId);
      return;
    }
    setChoosing("loading");
    planSteps(planId).then((steps) => {
      if (!steps || steps.length === 0) add(planId);
      else setChoosing({ planId, planTitle, steps });
    });
  };

  const add = (planId: string, targetItemId?: string) => {
    setOpen(false);
    setChoosing(null);
    startTransition(async () => {
      const outcome = await addToPlan(planId, item, occasion, targetItemId);
      if (outcome.ok)
        setResult({ planId: outcome.planId, planTitle: outcome.planTitle });
      else if (outcome.signedOut)
        router.push(`/login?next=${encodeURIComponent(returnTo)}`);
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
        <div
          id={menuId}
          className={`absolute left-0 z-30 w-72 ${openUp ? "bottom-full mb-2" : "mt-2"} animate-[menu-in_120ms_ease-out] rounded-xl border border-border bg-surface p-1.5 shadow-2xl motion-reduce:animate-none`}
        >
          {choosing === "loading" ? (
            <p className="px-3 py-3 text-sm text-muted">Loading the plan…</p>
          ) : choosing ? (
            <>
              <p className="px-3 pt-2 pb-1 text-xs text-muted">
                Where does it go in “{choosing.planTitle}”?
              </p>
              <ul className="max-h-72 overflow-y-auto">
                {/* Steps without a place first: the likeliest home for this one. */}
                {[...choosing.steps]
                  .sort((a, b) => Number(!!a.placeName) - Number(!!b.placeName))
                  .map((s) => (
                    <li key={s.id}>
                      <button
                        type="button"
                        onClick={() => add(choosing.planId, s.id)}
                        className="w-full rounded-lg px-3 py-2 text-left text-sm hover:bg-surface-2"
                      >
                        <span className="block truncate">
                          <span className="text-muted">Place for </span>
                          <span className="font-medium">{s.title}</span>
                        </span>
                        <span className="block truncate text-xs text-muted">
                          {s.startsAt
                            ? `${formatDay(s.startsAt.slice(0, 10))}, ${formatTime(s.startsAt)}`
                            : "No time yet"}
                          {s.placeName
                            ? ` · now at ${s.placeName} (replaces it)`
                            : ""}
                        </span>
                      </button>
                    </li>
                  ))}
                <li className="border-t border-border pt-1">
                  <button
                    type="button"
                    onClick={() => add(choosing.planId)}
                    className="w-full rounded-lg px-3 py-2 text-left text-sm font-medium text-accent hover:bg-surface-2"
                  >
                    + As a new step
                  </button>
                </li>
              </ul>
            </>
          ) : (
            <>
              <p className="px-3 pt-2 pb-1 text-xs text-muted">Add to…</p>
              <ul>
                <li>
                  <button
                    type="button"
                    onClick={() => add("new")}
                    className="w-full rounded-lg px-3 py-2 text-left text-sm font-medium text-accent hover:bg-surface-2"
                  >
                    + New plan
                  </button>
                </li>
                {plans.map((p) => (
                  <li key={p.id}>
                    <button
                      type="button"
                      onClick={() => pickPlan(p.id, p.title)}
                      className="flex w-full items-baseline justify-between gap-3 rounded-lg px-3 py-2 text-left text-sm hover:bg-surface-2"
                    >
                      <span className="truncate">{p.title}</span>
                      <span className="shrink-0 text-xs text-muted">
                        {formatDateRange(p.startDate, p.endDate) ??
                          "No date yet"}
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            </>
          )}
        </div>
      )}

      {result && "planId" in result && (
        <p role="status" className="mt-2 text-sm">
          Added to{" "}
          <Link
            href={`/plans/${result.planId}`}
            className="font-medium text-accent hover:underline"
          >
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
