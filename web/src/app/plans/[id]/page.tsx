import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { OccasionIcon } from "@/components/occasion-icon";
import { AddCustomItem, PlanDetailsForm, PlanItemEditor, PlanStatusActions } from "@/components/plan-editor";
import { Poster } from "@/components/poster";
import { getPlan, type PlanItemView } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";
import { experiencePhoto } from "@/lib/photos";
import { datesBetween, formatDateRange, formatDay, formatMoney, formatTime, statusLabels } from "@/lib/plan-format";

export const metadata: Metadata = { title: "Plan" };

export default function PlanPage(props: PageProps<"/plans/[id]">) {
  return (
    <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading plan" />}>
      <PlanEditor params={props.params} />
    </Suspense>
  );
}

async function PlanEditor({ params }: Pick<PageProps<"/plans/[id]">, "params">) {
  const { id } = await params;
  if (!(await getCurrentUser())) redirect(`/login?next=/plans/${id}`);
  const details = await getPlan(id);
  if (!details) notFound();

  const { plan, items } = details;
  const dates = plan.startDate ? datesBetween(plan.startDate, plan.endDate) : null;
  const when = formatDateRange(plan.startDate, plan.endDate);
  const total = plan.estimatedTotal;
  const overBudget = total !== null && details.budgetAmount !== null && total > details.budgetAmount;

  return (
    <article className="flex flex-col gap-4 sm:gap-6">
      <nav className="text-sm text-muted">
        <Link href="/plans" className="hover:text-accent">
          ← My plans
        </Link>
      </nav>

      <header className="flex flex-wrap items-start gap-4">
        <span className="grid size-12 shrink-0 place-items-center rounded-full bg-surface-2 text-accent">
          <OccasionIcon code={plan.occasion ?? "surprise-me"} className="size-6" />
        </span>
        <div className="min-w-0 flex-1 space-y-1">
          <h1 className="text-3xl font-semibold tracking-tight">{plan.title}</h1>
          <p className="text-sm text-muted">
            {statusLabels[plan.status]} · {when ?? "No date yet"} · Times in {plan.timeZone.replace(/_/g, " ")}
          </p>
          {total !== null && (
            <p className={`text-sm ${overBudget ? "text-danger" : "text-muted"}`}>
              Estimated total {formatMoney(total, plan.currency)}
              {details.budgetAmount !== null && ` of a ${formatMoney(details.budgetAmount, plan.currency)} budget`}
              {overBudget && " (over budget)"}
            </p>
          )}
        </div>
      </header>

      <PlanStatusActions planId={plan.id} status={plan.status} hasDate={plan.startDate !== null} />

      <section aria-labelledby="steps" className="space-y-4">
        <div className="flex items-baseline justify-between gap-4">
          <h2 id="steps" className="text-lg font-semibold tracking-tight">
            Steps
          </h2>
          <Link href={`/discover/${plan.occasion ?? "surprise-me"}`} className="text-sm text-muted hover:text-accent">
            Find more ideas →
          </Link>
        </div>

        {items.length === 0 ? (
          <p className="rounded-xl border border-border bg-surface p-6 text-sm text-muted">
            Nothing here yet. Use &ldquo;Add to plan&rdquo; on an idea or a title, or add your own step below.
          </p>
        ) : (
          <ol className="space-y-3">
            {items.map((item, i) => (
              <li key={item.id} className="space-y-3 rounded-xl border border-border bg-surface p-4">
                <ItemHeading item={item} />
                <PlanItemEditor planId={plan.id} item={item} dates={dates} currency={plan.currency} first={i === 0} last={i === items.length - 1} />
              </li>
            ))}
          </ol>
        )}

        <AddCustomItem planId={plan.id} dates={dates} />
      </section>

      <section aria-labelledby="details" className="space-y-3 border-t border-border pt-6">
        <h2 id="details" className="text-lg font-semibold tracking-tight">
          Plan details
        </h2>
        <PlanDetailsForm
          plan={{ id: plan.id, title: plan.title, startDate: plan.startDate, endDate: plan.endDate, budgetAmount: details.budgetAmount, currency: plan.currency, notes: details.notes }}
        />
      </section>
    </article>
  );
}

/** What the step is, with its picture and current time. Ideas and titles link to their pages. */
function ItemHeading({ item }: { item: PlanItemView }) {
  const href = item.itemType === "experience" ? `/experiences/${item.referenceId}` : item.itemType === "title" ? `/title/${item.referenceId}` : null;
  const photo = item.itemType === "experience" && item.referenceId ? experiencePhoto({ id: item.referenceId }) : null;
  const time = item.startsAt
    ? `${formatDay(item.startsAt)}, ${formatTime(item.startsAt)}${item.endsAt ? `–${formatTime(item.endsAt)}` : ""}`
    : "No time yet";

  return (
    <div className="flex items-center gap-3">
      <div className={`relative shrink-0 overflow-hidden rounded-lg bg-surface-2 ${item.itemType === "title" ? "w-10" : "size-14"}`}>
        {item.itemType === "title" ? (
          <Poster id={item.referenceId ?? item.id} title={item.title} path={item.posterPath} sizes="56px" />
        ) : photo ? (
          <Image src={photo.src} alt="" fill sizes="56px" className="object-cover" />
        ) : (
          <span className="grid size-full place-items-center text-xs text-muted">{item.itemType === "custom" ? "You" : "Idea"}</span>
        )}
      </div>
      <div className="min-w-0 flex-1">
        <h3 className="truncate font-semibold">
          {href && item.available ? (
            <Link href={href} className="hover:text-accent">
              {item.title}
            </Link>
          ) : (
            item.title
          )}
        </h3>
        <p className="truncate text-xs text-muted">
          {time}
          {item.subtitle && ` · ${item.subtitle}`}
          {!item.available && " · no longer available"}
        </p>
      </div>
    </div>
  );
}
