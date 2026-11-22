import type { Metadata } from "next";
import Image from "next/image";
import Link from "next/link";
import { notFound } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import { AddToCalendar } from "@/components/add-to-calendar";
import { OccasionIcon } from "@/components/occasion-icon";
import { KindBadge, PlaceLink, StopPlaceDetails } from "@/components/plan-stop";
import { Poster } from "@/components/poster";
import { getSharedPlan } from "@/lib/api/plans";
import { getViewerLocation } from "@/lib/location";
import { experiencePhoto } from "@/lib/photos";
import { eventTimeRange, formatDateRange, formatTime } from "@/lib/plan-format";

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
  if (!plan) notFound();
  // Units follow the viewer's own country (their location setting), not the plan's.
  const viewerCountry = (await getViewerLocation()).country;

  const when = formatDateRange(plan.startDate, plan.endDate);
  const time = eventTimeRange(plan.startTime, plan.endTime, plan.items);
  const cover = plan.coverIdeaId
    ? experiencePhoto({ id: plan.coverIdeaId })
    : null;
  const guests = plan.guests ?? [];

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
          {guests.length > 0 && (
            <p className="text-sm">👥 {["Host", ...guests].join(", ")}</p>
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

      <p className="text-center text-sm text-muted">
        Planned with Scoutzo.{" "}
        <Link
          href="/plans?new=1"
          className="font-semibold text-accent hover:underline"
        >
          Make your own plan →
        </Link>
      </p>
    </article>
  );
}
