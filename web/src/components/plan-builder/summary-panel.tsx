import Link from "next/link";
import { formatMoney } from "@/lib/plan-format";
import {
  fromSaved,
  summarize,
  type SavedPlanForBuilder,
} from "@/lib/plan-builder";

function duration(minutes: number) {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return h && m ? `${h} h ${m} min` : h ? `${h} h` : `${m} min`;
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
  const row = "flex items-baseline justify-between gap-3 text-sm";
  const edit = `/plans/${plan.plan.id}/edit`;
  return (
    <div className="space-y-4 rounded-2xl border border-border bg-surface p-4 sm:p-5">
      <h2 className="text-lg font-semibold">Plan summary</h2>
      <dl className="space-y-2">
        <div className={row}>
          <dt className="text-muted">Who & what</dt>
          <dd>
            {confirmed !== null
              ? `${confirmed} going`
              : `${draft.people} ${draft.people === 1 ? "person" : "people"}`}{" "}
            · {draft.items.length}{" "}
            {draft.items.length === 1 ? "activity" : "activities"}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Duration</dt>
          <dd>
            {s.spanMinutes !== null
              ? `${duration(s.spanMinutes)} (first to last start)`
              : "Pending"}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Known cost</dt>
          <dd>
            {s.knownCost === null
              ? draft.items.length
                ? "Pending"
                : "—"
              : `${formatMoney(s.knownCost, currency)}${s.unknownCostCount ? ` + ${s.unknownCostCount} unknown` : ""}`}
          </dd>
        </div>
        <div className={row}>
          <dt className="text-muted">Budget</dt>
          <dd>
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
