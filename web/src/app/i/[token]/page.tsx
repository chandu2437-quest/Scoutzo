import type { Metadata } from "next";
import Link from "next/link";
import { connection } from "next/server";
import { Suspense } from "react";
import { KindBadge, StopPlaceDetails } from "@/components/plan-stop";
import { RsvpForm } from "@/components/rsvp-form";
import { getInvite } from "@/lib/api/plans";
import { getViewerLocation } from "@/lib/location";
import { eventTimeRange, formatDateRange, formatTime } from "@/lib/plan-format";

export const metadata: Metadata = {
  title: "You're invited",
  robots: { index: false, follow: false },
};

/** A guest's personal invite (no account): the plan, and their answer. */
export default function InvitePage(props: PageProps<"/i/[token]">) {
  return (
    <Suspense
      fallback={
        <div
          className="mx-auto h-96 max-w-3xl animate-pulse rounded-2xl bg-surface"
          aria-label="Loading the invite"
        />
      }
    >
      <Invite params={props.params} />
    </Suspense>
  );
}

async function Invite({ params }: Pick<PageProps<"/i/[token]">, "params">) {
  const { token } = await params;
  await connection();
  const invite = await getInvite(token);
  if (!invite) {
    return (
      <div className="mx-auto max-w-md space-y-3 rounded-2xl border border-border bg-surface p-6 text-center">
        <h1 className="text-xl font-semibold">
          This invite is no longer available
        </h1>
        <p className="text-sm text-muted">Ask the organizer for a new link.</p>
      </div>
    );
  }
  const plan = invite.plan;
  const viewerCountry = (await getViewerLocation()).country;
  const when = formatDateRange(plan.startDate, plan.endDate);
  const time = eventTimeRange(
    plan.startTime ?? null,
    plan.endTime ?? null,
    plan.items,
  );

  return (
    <article className="mx-auto flex max-w-3xl flex-col gap-4 sm:gap-6">
      <header className="space-y-2 rounded-2xl bg-gradient-to-br from-accent/15 via-accent/5 to-transparent p-4 ring-1 ring-accent/20 sm:p-5">
        <p className="text-xs font-semibold tracking-wide text-accent uppercase">
          {invite.invitedAs}, you&apos;re invited
        </p>
        <h1 className="text-2xl leading-tight font-semibold tracking-tight sm:text-3xl">
          {plan.title}
        </h1>
        <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
          <span>
            📅 {when ?? "Date to be decided"}
            {time && <span className="font-semibold"> · ⏱ {time}</span>}
          </span>
          {plan.area && <span>📍 {plan.area}</span>}
          <span className="text-muted">
            👥 {invite.going + 1} going
            {invite.maybe ? ` · ${invite.maybe} maybe` : ""}
          </span>
        </p>
      </header>

      <RsvpForm token={token} invite={invite} />

      <section aria-labelledby="itinerary" className="space-y-2">
        <h2 id="itinerary" className="text-lg font-semibold tracking-tight">
          The plan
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
                <span className="min-w-0 flex-1 space-y-1">
                  <KindBadge
                    itemType={i.itemType}
                    kind={i.place?.kind ?? null}
                  />
                  <span className="block truncate font-semibold">
                    {i.title}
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
          href="/plans/new"
          className="font-semibold text-accent hover:underline"
        >
          Make your own plan →
        </Link>
      </p>
    </article>
  );
}
