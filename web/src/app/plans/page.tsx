import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { parsePicks } from "@/app/actions/plans";
import { NewPlanForm } from "@/components/new-plan-form";
import { PlanCard } from "@/components/plan-card";
import { listPlans, type PlanSummary } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";

export const metadata: Metadata = { title: "My plans" };

const views = [
  { code: "upcoming", name: "Upcoming" },
  { code: "drafts", name: "Drafts" },
  { code: "past", name: "Past" },
] as const;

export default function PlansPage(props: PageProps<"/plans">) {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <header className="space-y-1">
        <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">
          My plans
        </h1>
        <p className="text-sm text-muted">
          Your events: where you&apos;re going, when, and who&apos;s coming.
        </p>
      </header>
      <Suspense
        fallback={
          <div
            className="h-96 animate-pulse rounded-xl bg-surface"
            aria-label="Loading plans"
          />
        }
      >
        <Plans searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

async function Plans({
  searchParams,
}: Pick<PageProps<"/plans">, "searchParams">) {
  const params = await searchParams;
  const { view: raw, new: startNew } = params;
  const text = (key: string) =>
    typeof params[key] === "string"
      ? (params[key] as string).slice(0, 120)
      : undefined;
  const draft = {
    title: text("title"),
    startDate: text("startDate"),
    startTime: text("startTime"),
    picks: await parsePicks(
      typeof params.picks === "string" ? params.picks : "",
    ),
  };
  if (!(await getCurrentUser())) {
    // A friend from a shared plan: start a plan right away; we ask them to sign in when they save it.
    if (startNew !== "1") redirect("/login?next=/plans");
    return <NewPlanForm initialOpen draft={draft} signedIn={false} />;
  }
  const [upcoming, drafts, past] = await Promise.all([
    listPlans("upcoming"),
    listPlans("drafts"),
    listPlans("past"),
  ]);
  const lists = { upcoming, drafts, past };
  // Default: the first tab with something in it.
  const view =
    views.find((v) => v.code === raw)?.code ??
    views.find((v) => lists[v.code].length > 0)?.code ??
    "upcoming";

  return (
    <>
      <NewPlanForm initialOpen={startNew === "1"} draft={draft} />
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
      {/* Tabs (spec figure): Upcoming, Drafts, Past, and Saved (your saved ideas and titles). */}
      <nav
        aria-label="Plans"
        className="-mx-4 flex items-center gap-1 overflow-x-auto border-b border-border px-4 [scrollbar-width:none] sm:-mx-6 sm:px-6"
      >
        {views.map((v) => (
          <Link
            key={v.code}
            href={`/plans?view=${v.code}`}
            aria-current={v.code === view ? "page" : undefined}
            className={`-mb-px inline-flex h-11 shrink-0 items-center gap-1.5 border-b-2 px-3 text-sm whitespace-nowrap ${
              v.code === view
                ? "border-accent font-semibold text-fg"
                : "border-transparent text-muted hover:text-fg"
            }`}
          >
            {v.name}
            <span className="text-xs text-muted">{lists[v.code].length}</span>
          </Link>
        ))}
        <Link
          href="/saved"
          className="-mb-px inline-flex h-11 shrink-0 items-center border-b-2 border-transparent px-3 text-sm whitespace-nowrap text-muted hover:text-fg"
        >
          Saved →
        </Link>
      </nav>
      {lists[view].length === 0 ? (
        upcoming.length + drafts.length + past.length > 0 && (
          <p className="text-sm text-muted">Nothing here.</p>
        )
      ) : (
        <Section
          title={views.find((v) => v.code === view)!.name}
          plans={lists[view]}
        />
      )}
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
