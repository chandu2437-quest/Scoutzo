import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { NewPlanForm } from "@/components/new-plan-form";
import { PlanCard } from "@/components/plan-card";
import { getOccasions } from "@/lib/api/experiences";
import { listPlans, type PlanSummary } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";

export const metadata: Metadata = { title: "My plans" };

export default function PlansPage() {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <header className="space-y-1">
        <h1 className="text-3xl font-semibold tracking-tight">My plans</h1>
        <p className="text-muted">Upcoming and draft plans. Add ideas from any occasion with &ldquo;Add to plan&rdquo;.</p>
      </header>
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading plans" />}>
        <Plans />
      </Suspense>
    </div>
  );
}

async function Plans() {
  if (!(await getCurrentUser())) redirect("/login?next=/plans");
  const [upcoming, drafts, past, occasions] = await Promise.all([listPlans("upcoming"), listPlans("drafts"), listPlans("past"), getOccasions()]);

  return (
    <>
      <NewPlanForm occasions={occasions.filter((o) => !o.isDiscoveryMode)} />
      {upcoming.length + drafts.length + past.length === 0 && (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">No plans yet.</p>
          <p className="mt-1 text-sm text-muted">
            Pick an occasion on the{" "}
            <Link href="/" className="text-accent hover:underline">
              home page
            </Link>{" "}
            and use &ldquo;Add to plan&rdquo; on any idea.
          </p>
        </div>
      )}
      <Section title="Upcoming" plans={upcoming} />
      <Section title="Drafts" plans={drafts} />
      <Section title="Past" plans={past} />
    </>
  );
}

function Section({ title, plans }: { title: string; plans: PlanSummary[] }) {
  if (plans.length === 0) return null;
  const id = `plans-${title.toLowerCase()}`;
  return (
    <section aria-labelledby={id} className="space-y-3">
      <h2 id={id} className="text-lg font-semibold tracking-tight">
        {title}
      </h2>
      <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {plans.map((p) => (
          <li key={p.id}>
            <PlanCard plan={p} />
          </li>
        ))}
      </ul>
    </section>
  );
}
