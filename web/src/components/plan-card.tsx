import Link from "next/link";
import { formatMoney, formatTime, statusLabels } from "@/lib/plan-format";
import { OccasionIcon } from "./occasion-icon";

type CardPlan = {
  id: string;
  title: string;
  occasion: string | null;
  status: "draft" | "scheduled" | "completed" | "cancelled";
  startDate: string | null;
  endDate: string | null;
  itemCount: number;
  preview: { id: string; title: string }[];
  nextItem: { title: string; startsAt: string | null } | null;
  estimatedTotal: number | null;
  currency: string | null;
  startTime?: string | null;
  area?: string | null;
  guests?: string[] | null;
  placeNames?: string[] | null;
};

const months = [
  "JAN",
  "FEB",
  "MAR",
  "APR",
  "MAY",
  "JUN",
  "JUL",
  "AUG",
  "SEP",
  "OCT",
  "NOV",
  "DEC",
];

/** A plan as an event ticket: a date badge, the title, time and where, who's coming, and status. */
export function PlanCard({ plan }: { plan: CardPlan }) {
  const [, month, day] = plan.startDate?.split("-") ?? [];
  const time = plan.startTime
    ? formatTime(`2000-01-01T${plan.startTime}`)
    : plan.nextItem?.startsAt
      ? formatTime(plan.nextItem.startsAt)
      : null;
  const places = plan.placeNames ?? [];
  const where =
    places.length > 0
      ? `${places[0]}${places.length > 1 ? ` +${places.length - 1}` : ""}`
      : (plan.area ?? null);
  const guests = plan.guests ?? [];

  return (
    // Drafts open in the Plan Builder to continue planning; other plans open as the event.
    <Link
      href={
        plan.status === "draft" ? `/plans/${plan.id}/edit` : `/plans/${plan.id}`
      }
      className="group flex h-full gap-3 rounded-2xl border border-border bg-surface p-3 transition hover:border-accent sm:p-4"
    >
      {/* Date badge (or the occasion icon while undated). */}
      <span className="grid w-14 shrink-0 place-items-center self-start rounded-xl bg-accent/10 py-2 text-center text-accent">
        {plan.startDate ? (
          <>
            <span className="text-[11px] leading-none font-bold tracking-wide">
              {months[Number(month) - 1]}
            </span>
            <span className="text-2xl leading-tight font-bold">
              {Number(day)}
            </span>
          </>
        ) : (
          <OccasionIcon
            code={plan.occasion ?? "surprise-me"}
            className="my-1.5 size-6"
          />
        )}
      </span>
      <span className="min-w-0 flex-1 space-y-1">
        <span className="block truncate font-semibold group-hover:text-accent">
          {plan.title}
        </span>
        <span className="block truncate text-sm text-muted">
          {[time, where].filter(Boolean).join(" · ") ||
            (plan.startDate ? "Time and place not set" : "No date yet")}
        </span>
        <span className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs text-muted">
          <span>👥 You{guests.length > 0 ? ` + ${guests.length}` : ""}</span>
          <span aria-hidden>·</span>
          <span>
            {plan.itemCount} {plan.itemCount === 1 ? "step" : "steps"}
          </span>
          {plan.estimatedTotal !== null && (
            <>
              <span aria-hidden>·</span>
              <span>~{formatMoney(plan.estimatedTotal, plan.currency)}</span>
            </>
          )}
          <span
            className={`ml-auto rounded-full px-2 py-0.5 font-semibold ${plan.status === "scheduled" ? "bg-emerald-500/15 text-emerald-600" : "bg-surface-2"}`}
          >
            {plan.status === "draft"
              ? "Draft · Continue →"
              : statusLabels[plan.status]}
          </span>
        </span>
      </span>
    </Link>
  );
}
