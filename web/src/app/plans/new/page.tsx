import type { Metadata } from "next";
import { connection } from "next/server";
import { Suspense } from "react";
import { PlanBuilder } from "@/components/plan-builder/builder";
import { getSharedPlan } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";
import { fromShared } from "@/lib/plan-builder";
import { getViewerLocation } from "@/lib/location";

export const metadata: Metadata = { title: "Create your plan" };

/** The Plan Builder (spec v4). Open to everyone: signing in is asked for only when saving. */
export default function NewPlanPage(props: PageProps<"/plans/new">) {
  return (
    <Suspense
      fallback={
        <div
          className="mx-auto h-[600px] max-w-[1440px] animate-pulse rounded-2xl bg-surface"
          aria-label="Loading the plan builder"
        />
      }
    >
      <Builder searchParams={props.searchParams} />
    </Suspense>
  );
}

async function Builder({
  searchParams,
}: Pick<PageProps<"/plans/new">, "searchParams">) {
  await connection();
  const [user, location, params] = await Promise.all([
    getCurrentUser(),
    getViewerLocation(),
    searchParams,
  ]);
  // ?from=<token>: "Make this plan mine" on a shared plan; the copy uses only what the link shows.
  const token =
    typeof params.from === "string" &&
    /^[A-Za-z0-9_-]{22,43}$/.test(params.from)
      ? params.from
      : null;
  const shared = token ? await getSharedPlan(token) : null;
  // ?handoff=1: an itinerary from an idea page, waiting in this browser's storage.
  // ?import=1: back from signing in; the draft on this device is saved to the account once.
  return (
    <PlanBuilder
      signedIn={!!user}
      currency={shared?.currency ?? (location.country === "US" ? "USD" : "INR")}
      autoImport={params.import === "1"}
      seed={shared ? fromShared(shared) : null}
      handoff={params.handoff === "1"}
    />
  );
}
