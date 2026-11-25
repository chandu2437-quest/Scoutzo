import Link from "next/link";
import type { PlannableIdea } from "@/lib/api/experiences";
import { planLink } from "@/lib/plan-link";

/**
 * "Plan it now": the occasion's plannable ideas as one-tap cards. Each opens the idea page and starts planning at once
 * (real places, open hours, travel, showtimes where available). Nothing is generated until a card is tapped, so showing the
 * row costs no provider calls.
 */
export function PlanItNow({
  ideas,
  occasion,
  date,
  heading = "Plan it now",
  note,
}: {
  ideas: PlannableIdea[];
  occasion: string;
  date?: string | null;
  heading?: string;
  note?: string;
}) {
  if (ideas.length === 0) return null;
  return (
    <section aria-labelledby="plan-it-now" className="space-y-2">
      <div className="flex flex-wrap items-baseline gap-x-3">
        <h2 id="plan-it-now" className="text-lg font-semibold tracking-tight">
          {heading}
        </h2>
        <p className="text-sm text-muted">{note ?? "Real places that are open, with travel times. One tap."}</p>
      </div>
      <ul className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {ideas.slice(0, 4).map((p) => (
          <li key={p.template.slug}>
            <Link
              href={planLink(p.ideaId, { from: occasion, date })}
              className="group flex h-full flex-col gap-2 rounded-xl border border-border bg-surface p-4 transition hover:border-accent"
            >
              <span className="text-base font-semibold group-hover:text-accent">{p.template.name}</span>
              <span className="flex flex-wrap items-center gap-1 text-xs text-muted">
                {p.template.steps.map((s, i) => (
                  <span key={s.key} className="inline-flex items-center gap-1">
                    {i > 0 && <span aria-hidden>→</span>}
                    <span className="rounded-full bg-surface-2 px-2 py-0.5">
                      {s.label}
                      {!s.required && " (optional)"}
                    </span>
                  </span>
                ))}
              </span>
              <span className="line-clamp-2 text-sm text-muted">{p.template.description}</span>
              <span className="mt-auto pt-1 text-sm font-semibold text-accent">Plan it →</span>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
}
