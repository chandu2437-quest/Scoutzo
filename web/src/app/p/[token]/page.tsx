import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { AddToCalendar } from "@/components/add-to-calendar";
import { OccasionIcon } from "@/components/occasion-icon";
import { KindBadge, PlaceLink, StopPlaceDetails } from "@/components/plan-stop";
import { Poster } from "@/components/poster";
import { getSharedPlan } from "@/lib/api/plans";
import { getViewerLocation } from "@/lib/location";
import { experiencePhoto } from "@/lib/photos";
import {
  eventTimeRange,
  formatDateRange,
  formatMoney,
  formatTime,
} from "@/lib/plan-format";

export const metadata: Metadata = {
  title: "Shared plan",
  robots: { index: false, follow: false },
};

export default function SharedPlanPage(props: PageProps<"/p/[token]">) {
  return (
    <Suspense
      fallback={
        <div
          className="h-96 animate-pulse rounded-xl bg-surface"
          aria-label="Loading plan"
        />
      }
    >
      <Shared params={props.params} />
    </Suspense>
  );
}

/**
 * A plan a friend shared: read-only, no sign-in. Shows when, where, who's coming and the itinerary with Directions, plus
 * Add to calendar. The owner's notes, costs and budget are never included.
 */
async function Shared({ params }: Pick<PageProps<"/p/[token]">, "params">) {
  const { token } = await params;
  await connection();
  const plan = await getSharedPlan(token);
  // Unknown, revoked and expired links all look the same (no hint which).
  if (!plan) return <LinkGone />;
  // Units follow the viewer's own country (their location setting), not the plan's.
  const viewerCountry = (await getViewerLocation()).country;

  const when = formatDateRange(plan.startDate, plan.endDate);
  const time = eventTimeRange(plan.startTime, plan.endTime, plan.items);
  const cover = plan.coverIdeaId
    ? experiencePhoto({ id: plan.coverIdeaId })
    : null;

  return (
    <article className="mx-auto flex max-w-3xl flex-col gap-4 sm:gap-6">
      <header className="overflow-hidden rounded-2xl bg-gradient-to-br from-accent/15 via-accent/5 to-transparent ring-1 ring-accent/20">
        {cover && (
          <div className="relative h-28 sm:h-36">
            <Image
              src={cover.src}
              alt=""
              fill
              sizes="768px"
              className="object-cover"
              priority
            />
            <span
              aria-hidden
              className="absolute inset-0 bg-gradient-to-t from-bg/80 to-transparent"
            />
          </div>
        )}
        <div className="space-y-2 p-4 sm:p-5">
          <p className="flex items-center gap-2 text-xs font-semibold tracking-wide text-accent uppercase">
            <OccasionIcon
              code={plan.occasion ?? "surprise-me"}
              className="size-4"
            />
            You&apos;re invited
            <span className="rounded-full bg-bg/70 px-2 py-0.5 text-[10px] tracking-normal text-muted normal-case">
              Shared plan · View only
            </span>
          </p>
          <h1 className="text-2xl leading-tight font-semibold tracking-tight sm:text-3xl">
            {plan.title}
          </h1>
          <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
            <span>
              📅 {when ?? "Date to be decided"}
              {time && <span className="font-semibold"> · ⏱ {time}</span>}
            </span>
            <span className="text-muted">
              {plan.items.length} {plan.items.length === 1 ? "stop" : "stops"}
            </span>
            {plan.area && <span>📍 {plan.area}</span>}
          </p>
          {(plan.budgetAmount != null ||
            plan.items.some((i) => i.estimatedCost != null)) && (
            <p className="text-sm">
              💰{" "}
              {plan.items.some((i) => i.estimatedCost != null)
                ? `Estimated ${formatMoney(
                    plan.items.reduce(
                      (sum, i) => sum + (i.estimatedCost ?? 0),
                      0,
                    ),
                    plan.currency,
                  )}${plan.items.some((i) => i.estimatedCost == null) ? " so far (some costs unknown)" : ""}`
                : "Costs not estimated yet"}
              {plan.budgetAmount != null &&
                ` · budget ${formatMoney(plan.budgetAmount, plan.currency)}`}
            </p>
          )}
          {/* Guests are never named on a public link; only counts. */}
          {(plan.going > 0 || plan.maybe > 0) && (
            <p className="text-sm">
              👥 {plan.going + 1} going
              {plan.maybe ? ` · ${plan.maybe} maybe` : ""}
            </p>
          )}
          <div className="flex flex-wrap items-center gap-2 pt-1">
            {plan.routeUrl && (
              <a
                href={plan.routeUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex h-8 items-center gap-1.5 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg hover:opacity-90"
              >
                🗺 Route for the whole plan
              </a>
            )}
            <AddToCalendar
              planId={token}
              title={plan.title}
              items={plan.items.map((i, n) => ({
                id: `${token}-${n}`,
                title: i.title,
                subtitle: i.placeName ?? null,
                startsAtUtc: i.startsAtUtc ?? null,
                endsAtUtc: i.endsAtUtc ?? null,
              }))}
              compact
            />
          </div>
        </div>
      </header>

      <section aria-labelledby="itinerary" className="space-y-2">
        <h2 id="itinerary" className="text-lg font-semibold tracking-tight">
          Itinerary
        </h2>
        {plan.items.length === 0 ? (
          <p className="rounded-xl border border-border bg-surface p-5 text-sm text-muted">
            Nothing planned yet.
          </p>
        ) : (
          <ol className="space-y-2">
            {plan.items.map((i, n) => (
              <li
                key={n}
                className="flex gap-3 rounded-xl border border-border bg-surface p-3 sm:p-4"
              >
                <span className="w-16 shrink-0 pt-0.5 text-sm font-semibold tabular-nums sm:w-20">
                  {i.startsAt ? (
                    formatTime(i.startsAt)
                  ) : (
                    <span className="text-xs font-normal text-muted">—</span>
                  )}
                </span>
                {i.itemType === "title" && (
                  <span className="relative h-14 w-10 shrink-0 overflow-hidden rounded-lg bg-surface-2">
                    <Poster
                      id={i.referenceId ?? `${n}`}
                      title={i.title}
                      path={i.posterPath}
                      sizes="40px"
                    />
                  </span>
                )}
                <span className="min-w-0 flex-1 space-y-1">
                  <KindBadge
                    itemType={i.itemType}
                    kind={i.place?.kind ?? null}
                  />
                  <span className="flex min-w-0 items-center gap-2">
                    <span className="truncate font-semibold">
                      {i.referenceId && i.itemType !== "custom" ? (
                        <Link
                          href={
                            i.itemType === "title"
                              ? `/title/${i.referenceId}`
                              : `/experiences/${i.referenceId}`
                          }
                          className="hover:text-accent"
                        >
                          {i.title}
                        </Link>
                      ) : (
                        i.title
                      )}
                    </span>
                    <PlaceLink place={i.place} />
                  </span>
                  {i.place && (
                    <StopPlaceDetails
                      viewerCountry={viewerCountry}
                      place={i.place}
                      stepTitle={i.title}
                      country={
                        plan.timeZone.startsWith("America/") ? "US" : "IN"
                      }
                    />
                  )}
                </span>
              </li>
            ))}
          </ol>
        )}
      </section>

      {/* Make it yours (spec §15): a copy you can change, or a fresh plan. Works without an account. */}
      <section
        aria-label="Make it yours"
        className="space-y-2 rounded-2xl border border-border bg-surface p-4 text-center sm:p-5"
      >
        <p className="font-semibold">Like this plan?</p>
        <p className="text-sm text-muted">
          Make your own copy and change anything: the date, the places,
          who&apos;s coming. The original stays as it is. No account needed to
          start.
        </p>
        <div className="flex flex-wrap justify-center gap-2 pt-1">
          <Link
            href={`/plans/new?from=${encodeURIComponent(token)}`}
            className="inline-flex h-11 items-center rounded-xl bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90"
          >
            Make this plan mine
          </Link>
          <Link
            href="/plans/new"
            className="inline-flex h-11 items-center rounded-xl border border-border px-5 text-sm font-semibold hover:border-accent"
          >
            Start a new plan
          </Link>
        </div>
        {plan.updatedAt && (
          <p className="pt-1 text-xs text-muted">
            Last updated {formatUpdated(plan.updatedAt, plan.timeZone)}
          </p>
        )}
      </section>
      {/* Phones: the main action stays in reach. */}
      <div className="h-16 sm:hidden" aria-hidden />
      <div
        className="fixed inset-x-0 bottom-0 z-30 border-t border-border bg-bg/95 px-4 pt-3 backdrop-blur sm:hidden"
        style={{ paddingBottom: "calc(0.75rem + env(safe-area-inset-bottom))" }}
      >
        <Link
          href={`/plans/new?from=${encodeURIComponent(token)}`}
          className="flex h-12 w-full items-center justify-center rounded-xl bg-accent text-sm font-semibold text-accent-fg"
        >
          Make this plan mine
        </Link>
      </div>
    </article>
  );
}

/** In the plan's own time zone (the server's clock is UTC). */
function formatUpdated(iso: string, timeZone: string): string {
  try {
    return new Date(iso).toLocaleString("en-IN", {
      day: "numeric",
      month: "short",
      hour: "numeric",
      minute: "2-digit",
      timeZone,
    });
  } catch {
    return new Date(iso).toLocaleDateString("en-IN", {
      day: "numeric",
      month: "short",
    });
  }
}

/** The same answer for unknown, revoked and expired links. */
function LinkGone() {
  return (
    <div className="mx-auto max-w-md space-y-3 rounded-2xl border border-border bg-surface p-6 text-center">
      <h1 className="text-xl font-semibold">
        This link is no longer available
      </h1>
      <p className="text-sm text-muted">Ask your friend for a new link.</p>
      <Link
        href="/plans/new"
        className="inline-flex h-11 items-center rounded-xl bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90"
      >
        Start a plan of your own
      </Link>
    </div>
  );
}
