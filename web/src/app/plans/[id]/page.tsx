import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { Suspense } from "react";
import { AddToCalendar } from "@/components/add-to-calendar";
import { OccasionIcon } from "@/components/occasion-icon";
import {
  AddCustomItem,
  PlanDetailsForm,
  PlanItemEditor,
  PlanStatusActions,
} from "@/components/plan-editor";
import { Poster } from "@/components/poster";
import { getPlan, type PlanItemView } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";
import { experiencePhoto } from "@/lib/photos";
import {
  datesBetween,
  formatDateRange,
  formatDay,
  formatMoney,
  formatTime,
  statusLabels,
} from "@/lib/plan-format";

export const metadata: Metadata = { title: "Plan" };

export default function PlanPage(props: PageProps<"/plans/[id]">) {
  return (
    <Suspense
      fallback={
        <div
          className="h-96 animate-pulse rounded-xl bg-surface"
          aria-label="Loading plan"
        />
      }
    >
      <PlanEditor params={props.params} />
    </Suspense>
  );
}

async function PlanEditor({
  params,
}: Pick<PageProps<"/plans/[id]">, "params">) {
  const { id } = await params;
  if (!(await getCurrentUser())) redirect(`/login?next=/plans/${id}`);
  const details = await getPlan(id);
  if (!details) notFound();

  const { plan, items } = details;
  const dates = plan.startDate
    ? datesBetween(plan.startDate, plan.endDate)
    : null;
  const when = formatDateRange(plan.startDate, plan.endDate);
  const total = plan.estimatedTotal;
  const overBudget =
    total !== null &&
    details.budgetAmount !== null &&
    total > details.budgetAmount;

  return (
    <article className="flex flex-col gap-4 sm:gap-6">
      <nav className="text-sm text-muted">
        <Link href="/plans" className="hover:text-accent">
          ← My plans
        </Link>
      </nav>

      <header className="flex flex-wrap items-start gap-4">
        <span className="grid size-12 shrink-0 place-items-center rounded-full bg-surface-2 text-accent">
          <OccasionIcon
            code={plan.occasion ?? "surprise-me"}
            className="size-6"
          />
        </span>
        <div className="min-w-0 flex-1 space-y-1">
          <h1 className="text-3xl font-semibold tracking-tight">
            {plan.title}
          </h1>
          <p className="text-sm text-muted">
            {statusLabels[plan.status]} · {when ?? "No date yet"} · Times in{" "}
            {plan.timeZone.replace(/_/g, " ")}
          </p>
        </div>
      </header>

      {/* Timeline on the left, a sticky summary on the right (spec figure); stacked on phones. */}
      <div className="grid items-start gap-4 sm:gap-6 lg:grid-cols-[1fr_20rem]">
        <section aria-labelledby="steps" className="space-y-4">
          <div className="flex items-baseline justify-between gap-4">
            <h2 id="steps" className="text-lg font-semibold tracking-tight">
              Steps
            </h2>
            <Link
              href={`/discover/${plan.occasion ?? "surprise-me"}`}
              className="text-sm text-muted hover:text-accent"
            >
              Find more ideas →
            </Link>
          </div>

          {items.length === 0 ? (
            <p className="rounded-xl border border-border bg-surface p-6 text-sm text-muted">
              Nothing here yet. Use &ldquo;Add to plan&rdquo; on an idea or a
              title, or add your own step below.
            </p>
          ) : (
            <ol className="space-y-3">
              {items.map((item, i) => (
                <li key={item.id} className="space-y-3">
                  {i > 0 && <Gap before={items[i - 1]} after={item} />}
                  <div className="space-y-3 rounded-xl border border-border bg-surface p-4">
                    <ItemHeading item={item} />
                    <PlanItemEditor
                      planId={plan.id}
                      item={item}
                      dates={dates}
                      currency={plan.currency}
                      first={i === 0}
                      last={i === items.length - 1}
                    />
                  </div>
                </li>
              ))}
            </ol>
          )}

          <AddCustomItem planId={plan.id} dates={dates} />
        </section>

        <aside
          aria-labelledby="summary"
          className="space-y-3 rounded-2xl border border-border bg-surface p-4 lg:sticky lg:top-20"
        >
          <h2 id="summary" className="text-base font-semibold tracking-tight">
            Plan summary
          </h2>
          <dl className="space-y-1.5 text-sm">
            <div className="flex justify-between gap-3">
              <dt className="text-muted">When</dt>
              <dd className="text-right">{when ?? "No date yet"}</dd>
            </div>
            <div className="flex justify-between gap-3">
              <dt className="text-muted">Steps</dt>
              <dd>{items.length}</dd>
            </div>
            <div className="flex justify-between gap-3">
              <dt className="text-muted">Estimated total</dt>
              {/* Only from amounts the viewer entered; unknown is never shown as zero. */}
              <dd className={overBudget ? "text-danger" : undefined}>
                {total !== null
                  ? formatMoney(total, plan.currency)
                  : "Not known"}
              </dd>
            </div>
            {details.budgetAmount !== null && (
              <div className="flex justify-between gap-3">
                <dt className="text-muted">Budget</dt>
                <dd>
                  {formatMoney(details.budgetAmount, plan.currency)}
                  {overBudget && <span className="text-danger"> (over)</span>}
                </dd>
              </div>
            )}
          </dl>
          <PlanStatusActions
            planId={plan.id}
            status={plan.status}
            hasDate={plan.startDate !== null}
          />
          <AddToCalendar planId={plan.id} title={plan.title} items={items} />
          <div className="flex gap-2">
            {/* Not built yet (Sprint 4): shown so the layout is complete, clearly marked. */}
            {["Share", "Reminders"].map((label) => (
              <span
                key={label}
                title="Coming soon"
                aria-disabled
                className="inline-flex h-10 flex-1 cursor-not-allowed items-center justify-center rounded-lg border border-dashed border-border text-sm text-muted"
              >
                {label} · soon
              </span>
            ))}
          </div>
        </aside>
      </div>

      <section
        aria-labelledby="details"
        className="space-y-3 border-t border-border pt-6"
      >
        <h2 id="details" className="text-lg font-semibold tracking-tight">
          Plan details
        </h2>
        <PlanDetailsForm
          plan={{
            id: plan.id,
            title: plan.title,
            startDate: plan.startDate,
            endDate: plan.endDate,
            budgetAmount: details.budgetAmount,
            currency: plan.currency,
            notes: details.notes,
          }}
        />
      </section>
    </article>
  );
}

/** The time between two steps (from their real times), so travel is planned for; nothing when either has no time. */
function Gap({ before, after }: { before: PlanItemView; after: PlanItemView }) {
  const end = before.endsAtUtc ?? before.startsAtUtc;
  if (!end || !after.startsAtUtc) return null;
  const minutes = Math.round(
    (new Date(after.startsAtUtc).getTime() - new Date(end).getTime()) / 60000,
  );
  const label =
    minutes < 0
      ? "Overlaps the step before"
      : minutes === 0
        ? "No time to get there"
        : minutes < 90
          ? `${minutes} min to get there`
          : `${Math.round(minutes / 30) / 2} h until the next step`;
  return (
    <p
      className={`flex items-center gap-2 pl-6 text-xs ${minutes <= 0 ? "text-danger" : "text-muted"}`}
    >
      <span
        aria-hidden
        className="h-4 border-l-2 border-dashed border-border"
      />
      {label}
    </p>
  );
}

/** What the step is, with its picture and current time. Ideas and titles link to their pages. */
function ItemHeading({ item }: { item: PlanItemView }) {
  const href =
    item.itemType === "experience"
      ? `/experiences/${item.referenceId}`
      : item.itemType === "title"
        ? `/title/${item.referenceId}`
        : null;
  const photo =
    item.itemType === "experience" && item.referenceId
      ? experiencePhoto({ id: item.referenceId })
      : null;
  const time = item.startsAt
    ? `${formatDay(item.startsAt)}, ${formatTime(item.startsAt)}${item.endsAt ? `–${formatTime(item.endsAt)}` : ""}`
    : "No time yet";

  return (
    <div className="flex items-center gap-3">
      <div
        className={`relative shrink-0 overflow-hidden rounded-lg bg-surface-2 ${item.itemType === "title" ? "w-10" : "size-14"}`}
      >
        {item.itemType === "title" ? (
          <Poster
            id={item.referenceId ?? item.id}
            title={item.title}
            path={item.posterPath}
            sizes="56px"
          />
        ) : photo ? (
          <Image
            src={photo.src}
            alt=""
            fill
            sizes="56px"
            className="object-cover"
          />
        ) : (
          <span className="grid size-full place-items-center text-xs text-muted">
            {item.itemType === "custom" ? "You" : "Idea"}
          </span>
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
      {/* A map search for the place (we don't store provider places), for steps that name one. */}
      {item.itemType !== "title" && item.subtitle && (
        <a
          href={`https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(item.subtitle)}`}
          target="_blank"
          rel="noopener noreferrer"
          className="shrink-0 text-xs font-medium text-accent hover:underline"
        >
          Directions ↗
        </a>
      )}
    </div>
  );
}
