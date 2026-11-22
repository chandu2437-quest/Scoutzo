import type { Metadata } from "next";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import { PlanBuilder } from "@/components/plan-builder/builder";
import { getPlan } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";
import { fromSaved } from "@/lib/plan-builder";
import { experiencePhoto } from "@/lib/photos";

export const metadata: Metadata = { title: "Edit plan" };

/** A saved plan in the Plan Builder. Saving checks the version it was opened at (If-Match). */
export default function EditPlanPage(props: PageProps<"/plans/[id]/edit">) {
  return (
    <Suspense
      fallback={
        <div
          className="mx-auto h-[600px] max-w-[1440px] animate-pulse rounded-2xl bg-surface"
          aria-label="Loading the plan"
        />
      }
    >
      <Editor params={props.params} />
    </Suspense>
  );
}

async function Editor({
  params,
}: Pick<PageProps<"/plans/[id]/edit">, "params">) {
  const { id } = await params;
  await connection();
  if (!(await getCurrentUser()))
    redirect(`/login?next=${encodeURIComponent(`/plans/${id}/edit`)}`);
  const plan = await getPlan(id);
  if (!plan) notFound();
  const initial = fromSaved(
    plan,
    (ideaId) => experiencePhoto({ id: ideaId })?.src ?? null,
  );
  return (
    <div className="space-y-3">
      <Link
        href={`/plans/${id}`}
        className="inline-flex h-11 items-center text-sm text-muted hover:text-accent"
      >
        ← Back to the plan
      </Link>
      {/* Keyed by version: a newer saved version starts a fresh editor. */}
      <PlanBuilder
        key={plan.version ?? id}
        signedIn
        currency={plan.plan.currency ?? "INR"}
        initial={initial}
      />
    </div>
  );
}
