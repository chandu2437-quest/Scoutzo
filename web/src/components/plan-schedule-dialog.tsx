"use client";

import { track } from "@/components/usage-tracker";
import { useEffect, useRef, useState, useTransition } from "react";
import { schedulePlan, validatePlan } from "@/app/actions/plans";
import type { PlanValidation } from "@/lib/api/plans";
import { AddToCalendar } from "./add-to-calendar";
import { PlanReminders } from "./plan-reminders";
import { formatDay, formatMoney, formatTime } from "@/lib/plan-format";

type Choice = "earlier" | "later";

function offsetLabel(minutes: number): string {
  const sign = minutes < 0 ? "−" : "+";
  const abs = Math.abs(minutes);
  return `UTC${sign}${Math.floor(abs / 60)}${abs % 60 ? `:${String(abs % 60).padStart(2, "0")}` : ""}`;
}

/**
 * Spec v4 §8 schedule step: checks the saved plan first. Errors (no date, no steps) block scheduling and point to the fix;
 * a time that happens twice (clocks go back) needs a choice; warnings (unknown costs or travel, overlaps, steps still to
 * choose) need an explicit "schedule anyway". Nothing changes until Schedule is pressed. Scheduling is not booking.
 */
export function PlanScheduleDialog({
  planId,
  currency,
  onClose,
  onScheduled,
  onFixDate,
}: {
  planId: string;
  currency: string | null;
  onClose: () => void;
  onScheduled: () => void;
  /** Close and focus the plan's date (AT-08). */
  onFixDate: () => void;
}) {
  const [validation, setValidation] = useState<PlanValidation | null>(null);
  const [version, setVersion] = useState<string | null>(null);
  const [loadFailed, setLoadFailed] = useState(false);
  const [acknowledged, setAcknowledged] = useState(false);
  const [choices, setChoices] = useState<Record<string, Choice>>({});
  const [message, setMessage] = useState<string | null>(null);
  const [scheduled, setScheduled] = useState(false);
  const [pending, start] = useTransition();
  const panel = useRef<HTMLDivElement>(null);

  const load = (note: string | null = null) =>
    start(async () => {
      const result = await validatePlan(planId);
      if (!result) {
        setLoadFailed(true);
        return;
      }
      setValidation(result.validation);
      setVersion(result.version);
      setChoices(
        Object.fromEntries(
          result.validation.ambiguousTimes.map((a) => [
            `${a.itemId}:${a.field}`,
            a.chosen as Choice,
          ]),
        ),
      );
      setAcknowledged(false);
      setMessage(note);
    });

  useEffect(() => {
    load();
    const opener = document.activeElement as HTMLElement | null;
    panel.current?.focus();
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && onClose();
    document.addEventListener("keydown", onKey);
    return () => {
      document.removeEventListener("keydown", onKey);
      opener?.focus?.();
    };
    // Loads once when opened; `load` is recreated each render.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [planId, onClose]);

  const warnings = validation?.warnings ?? [];
  const errors = validation?.errors ?? [];
  const canSchedule =
    !!validation &&
    validation.ready &&
    (warnings.length === 0 || acknowledged) &&
    !pending;

  const schedule = () =>
    start(async () => {
      if (!validation) return;
      const result = await schedulePlan(
        planId,
        version,
        warnings.map((w) => w.key),
        validation.ambiguousTimes.map((a) => ({
          itemId: a.itemId,
          field: a.field,
          choice: choices[`${a.itemId}:${a.field}`] ?? (a.chosen as Choice),
        })),
      );
      if (result.ok) {
        setScheduled(true);
        track("plan_scheduled");
      } else if ("validation" in result) {
        setValidation(result.validation);
        setAcknowledged(false);
        setMessage(
          "Something changed: check the plan again before scheduling.",
        );
      } else if ("stale" in result) load(result.error);
      else setMessage(result.error);
    });

  return (
    <div
      className="fixed inset-0 z-50 flex items-end justify-center bg-black/40 sm:items-center sm:p-4"
      onClick={onClose}
    >
      <div
        ref={panel}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-labelledby="schedule-heading"
        aria-busy={pending}
        onClick={(e) => e.stopPropagation()}
        className="flex max-h-[85vh] w-full max-w-lg flex-col rounded-t-2xl border border-border bg-bg shadow-2xl outline-none sm:rounded-2xl"
        style={{ paddingBottom: "env(safe-area-inset-bottom)" }}
      >
        <div className="flex h-14 shrink-0 items-center justify-between gap-3 border-b border-border px-4">
          <h2
            id="schedule-heading"
            className="truncate text-base font-semibold"
          >
            {scheduled ? "Scheduled ✓" : "Schedule this plan?"}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="grid size-11 place-items-center rounded-full text-lg text-muted hover:bg-surface"
          >
            ×
          </button>
        </div>

        {scheduled ? (
          <>
            <div className="space-y-3 p-4 text-sm">
              <p role="status">
                It&apos;s on your upcoming plans. Want a reminder before it
                starts?
              </p>
              <PlanReminders planId={planId} compact />
              <AddToCalendar href={`/plans/${planId}/calendar`} hasDate />
            </div>
            <div className="flex shrink-0 border-t border-border p-4">
              <button
                type="button"
                onClick={onScheduled}
                className="h-11 w-full rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg"
              >
                Done
              </button>
            </div>
          </>
        ) : (
          <>
            <div className="min-h-0 space-y-4 overflow-y-auto p-4 text-sm">
              {loadFailed && (
                <p role="alert" className="text-danger">
                  The plan couldn&apos;t be checked. Close this and try again.
                </p>
              )}
              {!validation && !loadFailed && (
                <p className="text-muted">Checking the plan…</p>
              )}

              {message && (
                <p role="status" className="rounded-lg bg-surface px-3 py-2">
                  {message}
                </p>
              )}

              {errors.length > 0 && (
                <div className="space-y-2">
                  <p className="font-semibold">Before you can schedule it</p>
                  <ul className="space-y-2">
                    {errors.map((e) => (
                      <li
                        key={e.key}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-danger/40 px-3 py-2"
                      >
                        <span>{e.message}</span>
                        {e.field === "startDate" && (
                          <button
                            type="button"
                            onClick={onFixDate}
                            className="h-9 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg"
                          >
                            Pick a date
                          </button>
                        )}
                        {e.field === "items" && (
                          <button
                            type="button"
                            onClick={onClose}
                            className="h-9 rounded-lg border border-border px-3 text-[13px] font-semibold"
                          >
                            Add a step
                          </button>
                        )}
                      </li>
                    ))}
                  </ul>
                </div>
              )}

              {validation?.ready &&
                validation.ambiguousTimes.map((a) => {
                  const name = `${a.itemId}:${a.field}`;
                  const time = formatTime(a.local);
                  return (
                    <fieldset
                      key={name}
                      className="space-y-2 rounded-lg border border-border px-3 py-2"
                    >
                      <legend className="px-1 font-semibold">
                        {a.field === "endsAt" ? "Ends" : "Starts"} at {time} on{" "}
                        {formatDay(a.local)}: which one?
                      </legend>
                      <p className="text-xs text-muted">
                        The clocks go back that night, so {time} happens twice.
                        Which one is “{a.itemTitle}”?
                      </p>
                      {(["earlier", "later"] as const).map((choice) => (
                        <label
                          key={choice}
                          className="flex min-h-11 cursor-pointer items-center gap-2"
                        >
                          <input
                            type="radio"
                            name={name}
                            checked={(choices[name] ?? a.chosen) === choice}
                            onChange={() =>
                              setChoices((c) => ({ ...c, [name]: choice }))
                            }
                            className="size-4 accent-[var(--color-accent)]"
                          />
                          <span>
                            {time}, the{" "}
                            {choice === "earlier"
                              ? "first time (before the clocks go back"
                              : "second time (after the clocks go back"}
                            ,{" "}
                            {offsetLabel(
                              choice === "earlier"
                                ? a.earlierOffsetMinutes
                                : a.laterOffsetMinutes,
                            )}
                            )
                          </span>
                        </label>
                      ))}
                    </fieldset>
                  );
                })}

              {validation?.ready && warnings.length > 0 && (
                <div className="space-y-2">
                  <p className="font-semibold">Worth knowing</p>
                  <ul className="list-disc space-y-1 pl-5">
                    {warnings.map((w) => (
                      <li key={w.key}>{w.message}</li>
                    ))}
                  </ul>
                  <label className="flex min-h-11 cursor-pointer items-center gap-2 font-medium">
                    <input
                      type="checkbox"
                      checked={acknowledged}
                      onChange={(e) => setAcknowledged(e.target.checked)}
                      className="size-4 accent-[var(--color-accent)]"
                    />
                    I&apos;ve read these. Schedule it anyway.
                  </label>
                </div>
              )}

              {validation?.ready && (
                <p className="text-xs text-muted">
                  {validation.knownTotal != null && (
                    <>
                      Known cost {formatMoney(validation.knownTotal, currency)}
                      {validation.unknownCostCount > 0
                        ? ` + ${validation.unknownCostCount} unknown`
                        : ""}
                      .{" "}
                    </>
                  )}
                  Scheduling isn&apos;t booking: reserve tables and tickets
                  yourself.
                </p>
              )}
            </div>

            <div className="flex shrink-0 flex-col gap-2 border-t border-border p-4 sm:flex-row-reverse">
              <button
                type="button"
                disabled={!canSchedule}
                onClick={schedule}
                className="h-11 rounded-xl bg-accent px-4 text-sm font-semibold text-accent-fg disabled:opacity-50"
              >
                {pending && validation ? "Scheduling…" : "Schedule"}
              </button>
              <button
                type="button"
                onClick={onClose}
                className="h-11 rounded-xl px-4 text-sm text-muted hover:text-fg sm:mr-auto"
              >
                Not now
              </button>
            </div>
          </>
        )}
      </div>
    </div>
  );
}
