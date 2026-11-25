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
} from "@/components/plan-editor";
import { EventMenu, EventTitle, ShareEvent } from "@/components/plan-event";
import {
  AddToItinerary,
  LegacyPlaceFix,
  StepPlace,
  type StepView,
} from "@/components/plan-places";
import { KindBadge, PlaceLink } from "@/components/plan-stop";
import { PlanSummaryPanel } from "@/components/plan-builder/summary-panel";
import { PlanReminders } from "@/components/plan-reminders";
import { PeoplePanel } from "@/components/plan-people";
import { Poster } from "@/components/poster";
import { getPeople, getPlan, type PlanItemView } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";
import { getViewerLocation } from "@/lib/location";
import { experiencePhoto } from "@/lib/photos";
import {
  datesBetween,
  formatDateRange,
  formatMoney,
  formatTime,
  eventTimeRange,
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
      <PlanEvent params={props.params} />
    </Suspense>
  );
}

/**
 * A plan as an event: a header card (cover, title edited in place, when, where, who's coming, share, calendar, ⋯), then
 * the itinerary as a timeline of steps (each with its place and Directions; ✎ to edit), and one "+ Add to itinerary".
 */
async function PlanEvent({ params }: Pick<PageProps<"/plans/[id]">, "params">) {
  const { id } = await params;
  if (!(await getCurrentUser())) redirect(`/login?next=/plans/${id}`);
  const [details, people] = await Promise.all([getPlan(id), getPeople(id)]);
  if (!details) notFound();
  const viewerCountry = (await getViewerLocation()).country;

  const { plan, items } = details;
  const dates = plan.startDate
    ? datesBetween(plan.startDate, plan.endDate)
    : null;
  const when = formatDateRange(plan.startDate, plan.endDate);
  const time = eventTimeRange(plan.startTime, plan.endTime, items);
  const cover = plan.coverIdeaId
    ? experiencePhoto({ id: plan.coverIdeaId })
    : null;
  const total = plan.estimatedTotal;
  const overBudget =
    total !== null &&
    details.budgetAmount !== null &&
    total > details.budgetAmount;
  const steps: StepView[] = items.map((i) => ({
    id: i.id,
    itemType: i.itemType,
    title: i.title,
    placeName: i.placeName ?? null,
    placeUrl: i.placeUrl ?? null,
  }));
  const timed = items.filter((i) => i.startsAt);
  const needsLook = items.filter((i) => i.check).length;
  const untimed = items.filter((i) => !i.startsAt);

  return (
    <article className="flex flex-col gap-4 sm:gap-6">
      <nav className="text-sm text-muted">
        <Link href="/plans" className="hover:text-accent">
          ← My plans
        </Link>
      </nav>

      {/* The event header. */}
      <header className="relative z-10 rounded-2xl bg-gradient-to-br from-accent/15 via-accent/5 to-transparent ring-1 ring-accent/20">
        {cover && (
          <div className="relative h-28 overflow-hidden rounded-t-2xl sm:h-36">
            <Image
              src={cover.src}
              alt=""
              fill
              sizes="(min-width: 1536px) 1536px, 100vw"
              className="object-cover"
              priority
            />
            <span
              aria-hidden
              className="absolute inset-0 bg-gradient-to-t from-bg/80 to-transparent"
            />
          </div>
        )}
        <div className="space-y-3 p-4 sm:p-5">
          <p className="flex items-center gap-2 text-xs font-semibold tracking-wide text-accent uppercase">
            <OccasionIcon
              code={plan.occasion ?? "surprise-me"}
              className="size-4"
            />
            {plan.occasion ? plan.occasion.replace(/-/g, " ") : "Plan"} ·{" "}
            {statusLabels[plan.status]}
          </p>
          <EventTitle planId={plan.id} title={plan.title} />
          <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
            <span>
              <span aria-hidden>📅 </span>
              {when ?? "No date yet"}
              {time && <span className="font-semibold"> · ⏱ {time}</span>}
            </span>
            {plan.area && (
              <span>
                <span aria-hidden>📍 </span>
                {plan.area}
              </span>
            )}
            <details id="plan-details" className="group open:basis-full lg:relative lg:open:basis-auto">
              <summary className="cursor-pointer list-none text-[13px] font-semibold text-accent hover:underline [&::-webkit-details-marker]:hidden">
                {when ? "Edit date, time & place" : "Set date, time & place"}
              </summary>
              {/* Phones and tablets: full width under the header (anchored to the link it ran off-screen); hidden while closed so it never widens the page. */}
              <div className="z-30 mt-2 hidden rounded-xl border border-border bg-bg p-4 shadow-xl group-open:block lg:absolute lg:top-full lg:left-0 lg:w-[min(36rem,calc(100vw-2rem))]">
                <PlanDetailsForm
                  plan={{
                    id: plan.id,
                    title: plan.title,
                    startDate: plan.startDate,
                    endDate: plan.endDate,
                    startTime: plan.startTime ?? null,
                    endTime: plan.endTime ?? null,
                    area: plan.area ?? null,
                    budgetAmount: details.budgetAmount,
                    currency: plan.currency,
                    notes: details.notes,
                  }}
                />
              </div>
            </details>
          </div>
          <a
            href="#people"
            className="inline-flex h-9 w-fit items-center gap-1.5 text-sm hover:text-accent"
          >
            👥{" "}
            {people
              ? `${people.headcount.confirmed} going${people.headcount.maybe ? ` · ${people.headcount.maybe} maybe` : ""}${people.headcount.pending ? ` · ${people.headcount.pending} waiting` : ""}`
              : "You"}
            <span className="font-semibold text-accent">· Guests & RSVP</span>
          </a>
          {details.notes && (
            <p className="max-w-3xl text-sm text-muted">{details.notes}</p>
          )}
          <div className="flex flex-wrap items-center gap-2 pt-1">
            <Link
              href={`/plans/${plan.id}/edit`}
              className="inline-flex h-8 items-center gap-1.5 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg hover:opacity-90"
            >
              ✎ Edit plan
            </Link>
            <ShareEvent
              planId={plan.id}
              title={plan.title}
              sharing={details.sharing ?? null}
            />
            {details.routeUrl && (
              <a
                href={details.routeUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-border bg-bg/70 px-3 text-[13px] font-semibold hover:border-accent"
              >
                🗺 Route
              </a>
            )}
            <AddToCalendar
              href={`/plans/${plan.id}/calendar`}
              hasDate={plan.startDate !== null}
              compact
            />
            <EventMenu
              planId={plan.id}
              status={plan.status}
              currency={plan.currency}
            />
            {(total !== null || details.budgetAmount !== null) && (
              <span
                className={`text-[13px] ${overBudget ? "text-danger" : "text-muted"}`}
              >
                {total !== null
                  ? `Est. ${formatMoney(total, plan.currency)}`
                  : "No costs yet"}
                {details.budgetAmount !== null &&
                  ` of ${formatMoney(details.budgetAmount, plan.currency)} budget`}
              </span>
            )}
          </div>
        </div>
      </header>

      {/* The itinerary. */}
      {/* Itinerary, with the summary beside it on wide screens (below it on phones). */}
      <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_320px] lg:gap-6">
        <div className="min-w-0 space-y-4 sm:space-y-6">
          <section aria-labelledby="itinerary" className="min-w-0 space-y-3">
            <div className="flex items-baseline justify-between gap-4">
              <h2
                id="itinerary"
                className="text-lg font-semibold tracking-tight"
              >
                Itinerary
              </h2>
              <span className="text-xs text-muted">
                Times in {plan.timeZone.replace(/_/g, " ")}
              </span>
            </div>
            {needsLook > 0 && (
              <p role="status" className="rounded-lg border border-warn-border bg-warn-bg px-3 py-2 text-sm text-warn">
                ⚠️ {needsLook === 1 ? "1 stop needs" : `${needsLook} stops need`} a look:
                Google Maps shows a change since you planned (regular hours; holidays aren&apos;t known).
              </p>
            )}

            {items.length === 0 ? (
              <p className="rounded-xl border border-border bg-surface p-5 text-sm text-muted">
                Nothing planned yet. Add a restaurant, an activity, a movie or
                your own step below.
              </p>
            ) : (
              <ol className="space-y-2">
                {timed.map((item, i) => (
                  <li key={item.id} className="space-y-2">
                    {i > 0 && <Gap before={timed[i - 1]} after={item} />}
                    <StepRow
                      viewerCountry={viewerCountry}
                      planId={plan.id}
                      item={item}
                      steps={steps}
                      area={plan.area ?? null}
                      dates={dates}
                      currency={plan.currency}
                      index={items.indexOf(item)}
                      count={items.length}
                    />
                  </li>
                ))}
                {untimed.length > 0 && (
                  <li
                    className="pt-2 text-xs font-semibold tracking-wide text-muted uppercase"
                    aria-hidden
                  >
                    No time yet
                  </li>
                )}
                {untimed.map((item) => (
                  <li key={item.id}>
                    <StepRow
                      viewerCountry={viewerCountry}
                      planId={plan.id}
                      item={item}
                      steps={steps}
                      area={plan.area ?? null}
                      dates={dates}
                      currency={plan.currency}
                      index={items.indexOf(item)}
                      count={items.length}
                    />
                  </li>
                ))}
              </ol>
            )}

            <AddToItinerary
              planId={plan.id}
              occasion={plan.occasion}
              area={plan.area ?? null}
            >
              <AddCustomItem planId={plan.id} dates={dates} />
            </AddToItinerary>
          </section>
          {people && (
            <PeoplePanel planId={plan.id} title={plan.title} people={people} />
          )}
        </div>
        <aside>
          <div className="lg:sticky lg:top-[88px]">
            <PlanSummaryPanel
              plan={details}
              confirmed={
                people && people.invitations.length > 0
                  ? people.headcount.confirmed
                  : null
              }
            />
            {plan.status === "scheduled" && (
              <div className="mt-4 rounded-2xl border border-border p-4">
                <PlanReminders planId={plan.id} />
              </div>
            )}
          </div>
        </aside>
      </div>
    </article>
  );
}

/** One step of the itinerary: time, picture, title, its place (Directions), and ✎ to edit it. */
function StepRow({
  planId,
  item,
  steps,
  area,
  dates,
  currency,
  index,
  count,
  viewerCountry,
}: {
  planId: string;
  item: PlanItemView;
  steps: StepView[];
  area: string | null;
  dates: string[] | null;
  currency: string | null;
  index: number;
  count: number;
  viewerCountry: string;
}) {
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
  const step = steps.find((s) => s.id === item.id)!;
  // Saved by an older version: the place lives in the notes as a Google Maps link, not as a place.
  // Saved by an older version: the place is a Google Maps link in the notes, not a real place (it may also carry a
  // place name that was never a place: no provider id).
  const legacy =
    !item.place?.placeId &&
    !!item.notes &&
    /https:\/\/maps\.google\.com\/\?cid=/.test(item.notes);

  return (
    <div className="rounded-xl border border-border bg-surface p-3 sm:p-4">
      <div className="flex gap-3">
        <div className="w-16 shrink-0 pt-0.5 text-sm font-semibold tabular-nums sm:w-20">
          {item.startsAt ? (
            formatTime(item.startsAt)
          ) : (
            <span className="text-xs font-normal text-muted">—</span>
          )}
          {item.endsAt && (
            <span className="block text-xs font-normal text-muted">
              to {formatTime(item.endsAt)}
            </span>
          )}
        </div>
        <div
          className={`relative shrink-0 overflow-hidden rounded-lg bg-surface-2 ${item.itemType === "title" ? "h-14 w-10" : "size-12"}`}
        >
          {item.itemType === "title" ? (
            <Poster
              id={item.referenceId ?? item.id}
              title={item.title}
              path={item.posterPath}
              sizes="40px"
            />
          ) : photo ? (
            <Image
              src={photo.src}
              alt=""
              fill
              sizes="48px"
              className="object-cover"
            />
          ) : (
            <span
              className="grid size-full place-items-center text-lg"
              aria-hidden
            >
              {item.placeName ? "📍" : "✦"}
            </span>
          )}
        </div>
        <div className="min-w-0 flex-1 space-y-1.5">
          <div className="flex items-start justify-between gap-2">
            <div className="min-w-0">
              <KindBadge
                itemType={item.itemType}
                kind={item.place?.kind ?? null}
              />
              <div className="flex min-w-0 items-center gap-2">
                <h3 className="truncate font-semibold">
                  {href && item.available ? (
                    <Link href={href} className="hover:text-accent">
                      {item.title}
                    </Link>
                  ) : (
                    item.title
                  )}
                </h3>
                <PlaceLink place={item.place} />
              </div>
              {(item.subtitle || !item.available || item.notes) && (
                <p className="truncate text-xs text-muted">
                  {[
                    item.subtitle,
                    legacy ? null : item.notes,
                    !item.available ? "no longer available" : null,
                  ]
                    .filter(Boolean)
                    .join(" · ")}
                </p>
              )}
            </div>
            {item.estimatedCost !== null && (
              <span className="shrink-0 text-right text-xs text-muted">
                {formatMoney(item.groupCost ?? item.estimatedCost, currency)}
                {item.costBasis === "perPerson" && (
                  <span className="block">
                    {formatMoney(item.estimatedCost, currency)} per person
                  </span>
                )}
              </span>
            )}
          </div>
          {legacy && (
            <LegacyPlaceFix
              planId={planId}
              itemId={item.id}
              title={item.title}
              notes={item.notes!}
            />
          )}
          {!legacy && (
            <StepPlace
              planId={planId}
              step={step}
              place={item.place ?? null}
              check={item.check ?? null}
              others={steps.filter((s) => s.id !== item.id)}
              area={area}
              country={currency === "USD" ? "US" : "IN"}
              viewerCountry={viewerCountry}
            />
          )}
          <details className="group">
            <summary className="inline-flex cursor-pointer list-none items-center gap-1 text-[13px] text-muted hover:text-accent [&::-webkit-details-marker]:hidden">
              ✎{" "}
              <span className="group-open:hidden">Edit time, cost & notes</span>
              <span className="hidden group-open:inline">Close</span>
            </summary>
            <div className="mt-2 rounded-lg border border-border bg-bg p-3">
              <PlanItemEditor
                planId={planId}
                item={item}
                dates={dates}
                currency={currency}
                first={index === 0}
                last={index === count - 1}
              />
            </div>
          </details>
        </div>
      </div>
    </div>
  );
}

/** The time between two steps (from their real times), so travel is planned for. */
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
      className={`flex items-center gap-2 pl-7 text-xs sm:pl-9 ${minutes <= 0 ? "text-danger" : "text-muted"}`}
    >
      <span
        aria-hidden
        className="h-4 border-l-2 border-dashed border-border"
      />
      {label}
    </p>
  );
}
