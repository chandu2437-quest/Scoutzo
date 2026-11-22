import Link from "next/link";
import { formatMoney } from "@/lib/plan-format";
import {
  fromSaved,
  summarize,
  type BuilderDraft,
  type BuilderSummary,
  type SavedPlanForBuilder,
} from "@/lib/plan-builder";

export function duration(minutes: number) {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return h && m ? `${h} h ${m} min` : h ? `${h} h` : `${m} min`;
}

/**
 * The summary's numbers, shared by the builder and the plan page (spec §8): who and what, total time (first start to last
 * end, gaps included) and activity time (known durations; the rest counted as not estimated), known cost with the unknown
 * count, budget left so far, travel, and steps that start before the one before ends.
 */
export function SummaryFacts({
  draft,
  summary: s,
  currency,
  who = null,
}: {
  draft: BuilderDraft;
  summary: BuilderSummary;
  currency: string | null;
  /** Replaces "N people" (e.g. "3 going" from RSVP). */
  who?: string | null;
}) {
  const row = "flex items-baseline justify-between gap-3 text-sm";
  const n = draft.items.length;
  return (
    <>
      <dl className="space-y-2">
        <div className={row}>
          <dt className="text-muted">Who & what</dt>
          <dd className="text-right">
            {who ??
              `${draft.people} ${draft.people === 1 ? "person" : "people"}`}{" "}
            · {n} {n === 1 ? "activity" : "activities"}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Total time</dt>
          <dd className="text-right">
            {s.spanMinutes !== null
              ? `${duration(s.spanMinutes)}${s.spanToEnd ? "" : " (to the last start)"}`
              : "Pending"}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Activity time</dt>
          <dd className="text-right">
            {s.activityMinutes !== null
              ? `~${duration(s.activityMinutes)}${s.unknownDurationCount ? ` + ${s.unknownDurationCount} not estimated` : ""}`
              : n
                ? "Pending"
                : "—"}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Known cost</dt>
          <dd className="text-right">
            {s.knownCost === null
              ? n
                ? "Pending"
                : "—"
              : `${formatMoney(s.knownCost, currency)}${s.unknownCostCount ? ` + ${s.unknownCostCount} unknown` : ""}`}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Budget</dt>
          <dd className="text-right">
            {s.budget === null
              ? "Not set"
              : `${formatMoney(s.budget, currency)}${
                  s.remaining !== null && s.knownCost !== null
                    ? ` · ${s.remaining >= 0 ? `${formatMoney(s.remaining, currency)} left` : `${formatMoney(-s.remaining, currency)} over`}${s.unknownCostCount ? " so far" : ""}`
                    : ""
                }`}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Travel</dt>
          <dd className="text-muted">Not calculated</dd>
        </div>
      </dl>
      {s.overlaps.length > 0 && (
        <div className="space-y-1 rounded-lg border border-danger/40 bg-danger/10 p-3">
          <p className="text-xs font-semibold text-danger">Timing</p>
          <ul className="space-y-0.5 text-sm">
            {s.overlaps.map((o) => {
              const step = draft.items.find((i) => i.key === o.key);
              return (
                <li key={o.key}>
                  “{step?.title}” starts {duration(o.minutes)} before “{o.after}
                  ” ends.
                </li>
              );
            })}
          </ul>
        </div>
      )}
    </>
  );
}

/**
 * The plan's summary beside its itinerary (same numbers as the builder): who and what, duration, known cost with the
 * unknown count, budget left so far, travel, and what's still to choose, with Edit plan.
 */
export function PlanSummaryPanel({
  plan,
  confirmed = null,
}: {
  plan: SavedPlanForBuilder & { plan: { currency?: string | null } };
  /** People confirmed through RSVP (the organizer included), when the plan has guests. */
  confirmed?: number | null;
}) {
  const draft = fromSaved(plan);
  const s = summarize(draft);
  const currency = plan.plan.currency ?? null;
  const edit = `/plans/${plan.plan.id}/edit`;
  return (
    <div className="space-y-4 rounded-2xl border border-border bg-surface p-4 sm:p-5">
      <h2 className="text-lg font-semibold">Plan summary</h2>
      <SummaryFacts
        draft={draft}
        summary={s}
        currency={currency}
        who={confirmed !== null ? `${confirmed} going` : null}
      />
      {s.missing.length > 0 && (
        <div className="space-y-1 rounded-lg bg-accent/10 p-3">
          <p className="text-xs font-semibold text-accent">Still to choose</p>
          <ul className="space-y-0.5">
            {s.missing.map((m) => (
              <li key={m.key}>
                <Link
                  href={edit}
                  className="text-sm hover:text-accent hover:underline"
                >
                  {m.text}
                </Link>
              </li>
            ))}
          </ul>
        </div>
      )}
      <Link
        href={edit}
        className="flex h-12 w-full items-center justify-center rounded-xl bg-accent text-sm font-semibold text-accent-fg hover:opacity-90"
      >
        ✎ Edit plan
      </Link>
    </div>
  );
}
