"use client";

import { useEffect, useState, useTransition } from "react";
import { resendVerification } from "@/app/actions/auth";
import { getPlanReminders, setPlanReminders } from "@/app/actions/plans";
import type { PlanReminders as Reminders } from "@/lib/api/plans";
import { formatDay, formatTime } from "@/lib/plan-format";

/**
 * Email reminders for a scheduled plan (Sprint 4): off by default; the owner ticks "The day before" and/or "2 hours
 * before". Each change saves at once. They go to the account's confirmed address, sent by the hourly Worker (so up to an
 * hour early). Cancelling the plan or moving it back to draft stops them; changing its time moves them.
 */
export function PlanReminders({
  planId,
  compact = false,
}: {
  planId: string;
  /** In the schedule dialog: no heading. */
  compact?: boolean;
}) {
  const [reminders, setReminders] = useState<Reminders | null | "loading">(
    "loading",
  );
  const [error, setError] = useState<string | null>(null);
  const [resent, setResent] = useState<string | null>(null);
  const [pending, start] = useTransition();

  useEffect(() => {
    let live = true;
    getPlanReminders(planId).then(
      (r) => live && setReminders(r),
      () => live && setReminders(null),
    );
    return () => {
      live = false;
    };
  }, [planId]);

  if (reminders === "loading")
    return <p className="text-sm text-muted">Loading reminders…</p>;
  if (!reminders) return null;

  const on = reminders.options.filter((o) => o.on).map((o) => o.leadMinutes);
  const toggle = (lead: number, checked: boolean) =>
    start(async () => {
      setError(null);
      const next = checked ? [...on, lead] : on.filter((l) => l !== lead);
      const result = await setPlanReminders(planId, next);
      if (result.ok) setReminders(result.reminders);
      else setError(result.error);
    });
  const blocked = reminders.blocked;

  return (
    <section
      aria-labelledby={compact ? undefined : `reminders-${planId}`}
      aria-label={compact ? "Reminders" : undefined}
      className="space-y-2 text-sm"
    >
      {!compact && (
        <h2 id={`reminders-${planId}`} className="text-base font-semibold">
          Reminders
        </h2>
      )}
      {blocked === "notScheduled" ? (
        <p className="text-muted">
          Schedule the plan to get email reminders before it starts.
        </p>
      ) : blocked === "noDate" ? (
        <p className="text-muted">Pick a date to get reminders.</p>
      ) : (
        <>
          {blocked === "emailUnconfirmed" && !on.length && (
            <div className="space-y-1.5 rounded-lg bg-surface px-3 py-2">
              <p>
                Confirm your email address
                {reminders.email ? ` (${reminders.email})` : ""} to get
                reminders.
              </p>
              <button
                type="button"
                disabled={pending || !!resent}
                onClick={() =>
                  start(async () => {
                    const r = await resendVerification();
                    setResent(
                      r.done
                        ? "Sent: open the link in the email, then come back."
                        : (r.error ?? "Couldn't send it."),
                    );
                  })
                }
                className="h-9 rounded-lg border border-border px-3 text-[13px] font-semibold hover:border-accent disabled:opacity-60"
              >
                Resend confirmation email
              </button>
              {resent && (
                <p role="status" className="text-xs text-muted">
                  {resent}
                </p>
              )}
            </div>
          )}
          <ul className="space-y-1">
            {reminders.options.map((o) => (
              <li key={o.leadMinutes}>
                <label className="flex min-h-11 cursor-pointer items-center gap-3">
                  <input
                    type="checkbox"
                    checked={o.on}
                    // Turning off always works; turning on needs a confirmed address.
                    disabled={pending || (!o.on && blocked !== null)}
                    onChange={(e) => toggle(o.leadMinutes, e.target.checked)}
                    className="size-4 shrink-0 accent-[var(--color-accent)]"
                  />
                  <span className="min-w-0">
                    <span className="block font-medium">{o.label}</span>
                    {o.sendsAtLocal && (
                      <span className="block text-xs text-muted">
                        {o.sentAt
                          ? "Sent"
                          : `${formatDay(o.sendsAtLocal)}, ${formatTime(o.sendsAtLocal)}`}
                      </span>
                    )}
                  </span>
                </label>
              </li>
            ))}
          </ul>
          {reminders.email && blocked === null && (
            <p className="text-xs text-muted">
              By email to {reminders.email}, up to an hour early. Changing the
              plan&apos;s time moves them; cancelling it stops them. Each one
              re-checks your stops&apos; hours and, where a stop has a place,
              the forecast for the plan&apos;s hours.
            </p>
          )}
        </>
      )}
      {error && (
        <p role="alert" className="text-danger">
          {error}
        </p>
      )}
    </section>
  );
}
