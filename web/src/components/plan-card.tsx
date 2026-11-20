import Link from "next/link";
import { formatDateRange, formatDay, formatMoney, formatTime, statusLabels } from "@/lib/plan-format";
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
};

/** A plan in My Plans or on the home page: when, what's in it, what's next. */
export function PlanCard({ plan }: { plan: CardPlan }) {
  const when = formatDateRange(plan.startDate, plan.endDate);
  return (
    <Link href={`/plans/${plan.id}`} className="group flex h-full flex-col gap-3 rounded-xl border border-border bg-surface p-4 transition hover:border-accent">
      <div className="flex items-start gap-3">
        <span className="grid size-10 shrink-0 place-items-center rounded-full bg-surface-2 text-accent">
          <OccasionIcon code={plan.occasion ?? "surprise-me"} className="size-5" />
        </span>
        <div className="min-w-0 flex-1">
          <h3 className="truncate font-semibold group-hover:text-accent">{plan.title}</h3>
          <p className="text-xs text-muted">
            {when ?? "No date yet"} · {statusLabels[plan.status]}
          </p>
        </div>
      </div>
      {plan.itemCount === 0 ? (
        <p className="text-sm text-muted">Nothing added yet.</p>
      ) : (
        <ul className="space-y-0.5 text-sm text-muted">
          {plan.preview.map((i) => (
            <li key={i.id} className="truncate">
              · {i.title}
            </li>
          ))}
          {plan.itemCount > plan.preview.length && <li className="text-xs">+{plan.itemCount - plan.preview.length} more</li>}
        </ul>
      )}
      <p className="mt-auto text-xs text-muted">
        {plan.nextItem?.startsAt
          ? `Next: ${plan.nextItem.title}, ${formatDay(plan.nextItem.startsAt)} ${formatTime(plan.nextItem.startsAt)}`
          : `${plan.itemCount} ${plan.itemCount === 1 ? "step" : "steps"}`}
        {plan.estimatedTotal !== null && ` · about ${formatMoney(plan.estimatedTotal, plan.currency)}`}
      </p>
    </Link>
  );
}
