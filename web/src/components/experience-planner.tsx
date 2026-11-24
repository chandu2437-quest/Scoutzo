"use client";

import { useRouter } from "next/navigation";
import { useEffect, useId, useRef, useState, useTransition } from "react";
import {
  generateExperience,
  type CandidateStep,
  type ExperienceCandidate,
  type GenerateResponse,
  type PlanPreferences,
} from "@/app/actions/experiences";
import { getBookingLink } from "@/app/actions/showtimes";
import {
  candidateToDraft,
  clock,
  datePart,
  distance,
  handoffKey,
  legSource,
  legText,
  temperature,
  timePart,
} from "@/lib/experience-plan";
import { newKey } from "@/lib/plan-builder";

export type PlannerTemplate = {
  slug: string;
  name: string;
  description: string;
  /** The template takes a cuisine (one of its steps searches restaurants). */
  takesCuisine: boolean;
  /** The template happens at home: no travel mode. */
  atHome: boolean;
};

type Choice = { code: string; name: string };

/** Answers kept in this tab's memory for 10 minutes (never stored), so Back from the builder doesn't plan again. */
const memory = new Map<string, { at: number; data: GenerateResponse }>();
const memoryMs = 10 * 60 * 1000;

const missingText: Record<string, string> = {
  screenings: "Showtimes aren't available in your area yet, so the movie has no time.",
  events: "Live events aren't connected in your area yet.",
  streaming: "What's streaming in your country isn't connected to planning yet.",
  places: "Places couldn't be searched.",
  routes: "Travel times are estimates from distance.",
  weather: "The forecast isn't available.",
};

function ago(utc: string, now: number): string {
  const minutes = Math.max(0, Math.round((now - Date.parse(utc)) / 60000));
  return minutes < 1 ? "just now" : minutes < 60 ? `${minutes} min ago` : `${Math.round(minutes / 60)} h ago`;
}

/**
 * "Plan it for real" on an idea page (experience engine step 3): editable preferences with defaults, then up to three real
 * itineraries from POST /api/discovery/generate as tabs (no refetch when switching), each a timeline with times, places,
 * travel, sources and booking, beside a sticky summary. "Customise & save" hands the chosen one to the Plan Builder as a
 * draft on this device; signing in is asked for only when saving there. Nothing is generated until the person asks.
 */
export function ExperiencePlanner({
  template,
  country,
  dates,
  defaultPeople,
  cuisines,
  favouriteCuisines,
  signedIn,
}: {
  template: PlannerTemplate;
  country: string;
  /** Today and the next 6 days in the viewer's zone (the forecast range): value "YYYY-MM-DD", label "Today", "Wed 26". */
  dates: { value: string; label: string }[];
  defaultPeople: number;
  cuisines: Choice[];
  favouriteCuisines: string[];
  signedIn: boolean;
}) {
  const router = useRouter();
  const formId = useId();
  const [prefs, setPrefs] = useState<PlanPreferences>({
    templateSlug: template.slug,
    date: dates[0]?.value ?? null,
    start: null,
    partySize: defaultPeople,
    budget: null,
    mode: "car",
    cuisine: null,
  });
  const [budgetText, setBudgetText] = useState("");
  const [result, setResult] = useState<GenerateResponse | null>(null);
  const [error, setError] = useState<{ text: string; retry: boolean } | null>(null);
  const [selected, setSelected] = useState(0);
  const [pending, start] = useTransition();
  // The clock for "checked … ago" and expiry, refreshed each minute and when an answer arrives.
  const [now, setNow] = useState(() => Date.now());
  // Each request gets a number; Cancel (or a newer request) makes an older answer be ignored.
  const request = useRef(0);
  const [waiting, setWaiting] = useState(false);
  // One draft id per candidate: saving the same candidate twice makes one plan.
  const draftIds = useRef(new Map<string, string>());

  const memoKey = JSON.stringify({ ...prefs, budgetText });
  useEffect(() => {
    const hit = memory.get(memoKey);
    if (hit && Date.now() - hit.at < memoryMs && !result) {
      // Restored from this tab's memory after Back; not derived state.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setResult(hit.data);
    }
    // Only on mount: later changes wait for "Plan it".
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);
  // Re-render each minute so "checked … ago" and the expiry stay honest.
  useEffect(() => {
    if (!result) return;
    const t = setInterval(() => setNow(Date.now()), 60000);
    return () => clearInterval(t);
  }, [result]);

  const budgetInvalid = budgetText.trim() !== "" && !(Number(budgetText) > 0);
  const currencySymbol = country === "IN" ? "₹" : "$";

  const generate = () => {
    if (budgetInvalid) return;
    const id = ++request.current;
    setError(null);
    setWaiting(true);
    const body = { ...prefs, budget: budgetText.trim() === "" ? null : Number(budgetText) };
    start(async () => {
      const answer = await generateExperience(body);
      if (id !== request.current) return; // cancelled or superseded
      setWaiting(false);
      if (answer.ok) {
        memory.set(memoKey, { at: Date.now(), data: answer.data });
        setResult(answer.data);
        setSelected(0);
        setNow(Date.now());
      } else {
        setError({ text: answer.error, retry: answer.retry });
      }
    });
  };

  const cancel = () => {
    request.current++;
    setWaiting(false);
  };

  const save = (candidate: ExperienceCandidate) => {
    if (!result) return;
    let draftId = draftIds.current.get(candidate.id);
    if (!draftId) {
      draftId = newKey();
      draftIds.current.set(candidate.id, draftId);
    }
    const draft = candidateToDraft(result, candidate, {
      people: prefs.partySize,
      budget: budgetText.trim() === "" ? null : Number(budgetText),
      date: prefs.date,
      clientDraftId: draftId,
    });
    try {
      localStorage.setItem(handoffKey, JSON.stringify(draft));
    } catch {
      setError({ text: "This browser blocked saving the draft. Allow site storage and try again.", retry: false });
      return;
    }
    router.push("/plans/new?handoff=1");
  };

  const candidate = result?.candidates[selected] ?? null;
  const preferred = cuisines.filter((c) => favouriteCuisines.includes(c.code));
  const others = cuisines.filter((c) => !favouriteCuisines.includes(c.code));

  return (
    <section aria-labelledby={`${formId}-title`} className="space-y-4 rounded-2xl border border-border bg-surface p-4 sm:p-5">
      <div>
        <h2 id={`${formId}-title`} className="text-lg font-semibold tracking-tight">
          Plan it for real
        </h2>
        <p className="text-sm text-muted">{template.description}</p>
      </div>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          generate();
        }}
        className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-6"
      >
        <Field label="Day">
          <select
            value={prefs.date ?? ""}
            onChange={(e) => setPrefs({ ...prefs, date: e.target.value || null })}
            className="h-11 w-full rounded-lg border border-border bg-bg px-2 text-sm"
          >
            {dates.map((d) => (
              <option key={d.value} value={d.value}>
                {d.label}
              </option>
            ))}
          </select>
        </Field>
        <Field label="Start">
          <select
            value={prefs.start ?? ""}
            onChange={(e) => setPrefs({ ...prefs, start: e.target.value || null })}
            className="h-11 w-full rounded-lg border border-border bg-bg px-2 text-sm"
          >
            <option value="">Earliest that works</option>
            {Array.from({ length: 34 }, (_, i) => 7 * 60 + i * 30).map((m) => {
              const value = `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;
              return (
                <option key={value} value={value}>
                  {clock(value)}
                </option>
              );
            })}
          </select>
        </Field>
        <Field label="People">
          <input
            type="number"
            inputMode="numeric"
            min={1}
            max={20}
            value={prefs.partySize}
            onChange={(e) => setPrefs({ ...prefs, partySize: Math.min(20, Math.max(1, Math.round(Number(e.target.value)) || 1)) })}
            className="h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm"
          />
        </Field>
        <Field label={`Budget (${currencySymbol}, total)`} error={budgetInvalid ? "Enter an amount above 0." : null}>
          <input
            type="text"
            inputMode="decimal"
            placeholder="Optional"
            value={budgetText}
            onChange={(e) => setBudgetText(e.target.value)}
            aria-invalid={budgetInvalid}
            className="h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm"
          />
        </Field>
        {template.takesCuisine && cuisines.length > 0 && (
          <Field label="Cuisine">
            <select
              value={prefs.cuisine ?? ""}
              onChange={(e) => setPrefs({ ...prefs, cuisine: e.target.value || null })}
              className="h-11 w-full rounded-lg border border-border bg-bg px-2 text-sm"
            >
              <option value="">Any</option>
              {preferred.length > 0 && (
                <optgroup label="Your favourites">
                  {preferred.map((c) => (
                    <option key={c.code} value={c.code}>
                      {c.name}
                    </option>
                  ))}
                </optgroup>
              )}
              <optgroup label={preferred.length > 0 ? "More" : "Cuisines"}>
                {others.map((c) => (
                  <option key={c.code} value={c.code}>
                    {c.name}
                  </option>
                ))}
              </optgroup>
            </select>
          </Field>
        )}
        {!template.atHome && (
          <Field label="Getting around">
            <select
              value={prefs.mode}
              onChange={(e) => setPrefs({ ...prefs, mode: e.target.value as PlanPreferences["mode"] })}
              className="h-11 w-full rounded-lg border border-border bg-bg px-2 text-sm"
            >
              <option value="car">Drive</option>
              <option value="walk">Walk</option>
              {country === "IN" && <option value="scooter">Scooter</option>}
            </select>
          </Field>
        )}
        <div className="col-span-2 flex flex-wrap items-center gap-3 sm:col-span-3 lg:col-span-6">
          <button
            type="submit"
            disabled={waiting || budgetInvalid}
            className="h-11 rounded-lg bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60"
          >
            {waiting ? "Planning…" : result ? "Plan again" : "Plan it"}
          </button>
          {waiting && (
            <button type="button" onClick={cancel} className="h-11 rounded-lg px-3 text-sm text-muted hover:text-fg">
              Cancel
            </button>
          )}
          <p className="text-xs text-muted">Real places, open hours and travel times. Nothing is booked or saved until you choose.</p>
        </div>
      </form>

      <div aria-live="polite" className="sr-only">
        {waiting ? "Planning your itinerary…" : result ? `${result.candidates.length} itineraries ready.` : ""}
      </div>

      {waiting && pending && <PlannerSkeleton />}

      {error && !waiting && (
        <div role="alert" className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-danger/40 bg-danger/10 p-3 text-sm">
          <span>{error.text}</span>
          {error.retry && (
            <button type="button" onClick={generate} className="h-11 rounded-lg border border-border px-3 font-semibold">
              Try again
            </button>
          )}
        </div>
      )}

      {result && !waiting && (
        <Results
          result={result}
          selected={selected}
          onSelect={setSelected}
          candidate={candidate}
          country={country}
          budget={budgetText.trim() === "" ? null : Number(budgetText)}
          signedIn={signedIn}
          onSave={save}
          onRefresh={generate}
          now={now}
        />
      )}
    </section>
  );
}

function Field({ label, error, children }: { label: string; error?: string | null; children: React.ReactNode }) {
  return (
    <label className="block min-w-0 text-xs font-medium text-muted">
      {label}
      <span className="mt-1 block text-fg">{children}</span>
      {error && <span className="mt-1 block text-danger">{error}</span>}
    </label>
  );
}

function PlannerSkeleton() {
  return (
    <div className="grid gap-4 lg:grid-cols-[1fr_20rem]" aria-hidden>
      <div className="space-y-3">
        <div className="h-11 w-72 animate-pulse rounded-lg bg-surface-2" />
        {[0, 1, 2].map((i) => (
          <div key={i} className="h-24 animate-pulse rounded-xl bg-surface-2" />
        ))}
      </div>
      <div className="h-64 animate-pulse rounded-xl bg-surface-2" />
    </div>
  );
}

function Results({
  result,
  selected,
  onSelect,
  candidate,
  country,
  budget,
  signedIn,
  onSave,
  onRefresh,
  now,
}: {
  now: number;
  result: GenerateResponse;
  selected: number;
  onSelect: (i: number) => void;
  candidate: ExperienceCandidate | null;
  country: string;
  budget: number | null;
  signedIn: boolean;
  onSave: (c: ExperienceCandidate) => void;
  onRefresh: () => void;
}) {
  const tabsId = useId();
  if (!candidate) {
    return (
      <div role="status" className="space-y-2 rounded-xl border border-border bg-bg p-4 text-sm">
        <p className="font-semibold">No itinerary fits right now.</p>
        <p className="text-muted">{result.note ?? "Try another day or a later start, or walk/drive instead."}</p>
        <MissingList missing={result.missing} />
      </div>
    );
  }
  const expired = Date.parse(candidate.expiresAtUtc) < now;
  const ideaOnly = candidate.status === "ideaOnly";

  return (
    <div className="space-y-3">
      {result.candidates.length > 1 && (
        <div
          role="tablist"
          aria-label="Itineraries"
          className="flex gap-2 overflow-x-auto"
          onKeyDown={(e) => {
            if (e.key !== "ArrowRight" && e.key !== "ArrowLeft") return;
            const next = (selected + (e.key === "ArrowRight" ? 1 : result.candidates.length - 1)) % result.candidates.length;
            onSelect(next);
            document.getElementById(`${tabsId}-tab-${next}`)?.focus();
          }}
        >
          {result.candidates.map((c, i) => (
            <button
              key={c.id}
              id={`${tabsId}-tab-${i}`}
              type="button"
              role="tab"
              aria-selected={i === selected}
              aria-controls={`${tabsId}-panel`}
              tabIndex={i === selected ? 0 : -1}
              onClick={() => onSelect(i)}
              className={`h-11 shrink-0 rounded-lg px-4 text-sm font-semibold transition ${
                i === selected ? "bg-accent text-accent-fg" : "border border-border bg-bg hover:border-accent"
              }`}
            >
              {c.label}
              {c.start && <span className="ml-2 font-normal opacity-80">{clock(timePart(c.start))}</span>}
            </button>
          ))}
        </div>
      )}

      {(ideaOnly || result.missing.length > 0) && (
        <div className="space-y-1 rounded-xl border border-warn-border bg-warn-bg p-3 text-sm text-warn">
          {ideaOnly && <p className="font-semibold">Idea only: real places, but no confirmed times.</p>}
          <MissingList missing={result.missing} />
        </div>
      )}
      {expired && (
        <div role="status" className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-border bg-bg p-3 text-sm">
          <span>These times were checked a while ago and may have changed.</span>
          <button type="button" onClick={onRefresh} className="h-11 rounded-lg border border-border px-3 font-semibold">
            Check again
          </button>
        </div>
      )}

      <div id={`${tabsId}-panel`} role="tabpanel" aria-labelledby={`${tabsId}-tab-${selected}`} className="grid gap-4 pb-20 lg:grid-cols-[1fr_20rem] lg:pb-0">
        <Timeline candidate={candidate} result={result} now={now} />
        <aside className="lg:sticky lg:top-20 lg:self-start">
          <Summary candidate={candidate} result={result} country={country} budget={budget} signedIn={signedIn} onSave={onSave} />
        </aside>
      </div>

      {/* Phones: the main action stays reachable above the home indicator. */}
      <div className="fixed inset-x-0 bottom-0 z-20 border-t border-border bg-bg/95 px-4 pt-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] backdrop-blur lg:hidden">
        <button
          type="button"
          onClick={() => onSave(candidate)}
          className="h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg hover:opacity-90"
        >
          Customise & save · {candidate.label}
        </button>
      </div>
    </div>
  );
}

function MissingList({ missing }: { missing: string[] }) {
  if (missing.length === 0) return null;
  return (
    <ul className="list-inside list-disc">
      {missing.map((m) => (
        <li key={m}>{missingText[m] ?? `${m} isn't available here yet.`}</li>
      ))}
    </ul>
  );
}

function Timeline({ candidate, result, now }: { candidate: ExperienceCandidate; result: GenerateResponse; now: number }) {
  const unit = result.context.distanceUnit;
  const legs = new Map(candidate.legs.map((l) => [l.to, l]));
  return (
    <ol className="space-y-2">
      {candidate.steps.map((step) => {
        const leg = legs.get(step.key);
        return (
          <li key={step.key} className="space-y-2">
            {leg && step.included && (
              <p className="flex items-center gap-2 pl-4 text-xs text-muted">
                <span aria-hidden>{leg.mode === "walk" ? "🚶" : leg.mode === "scooter" ? "🛵" : "🚗"}</span>
                {legText(leg, unit)}
                {leg.bufferMinutes > 0 && ` + ${leg.bufferMinutes} min to spare`}
                <span className="opacity-80">· {legSource(leg)}</span>
              </p>
            )}
            <StepCard step={step} context={result.context} now={now} />
          </li>
        );
      })}
    </ol>
  );
}

function StepCard({ step, context, now }: { step: CandidateStep; context: GenerateResponse["context"]; now: number }) {
  const [booking, setBooking] = useState<string | null>(null);
  const [pending, start] = useTransition();
  if (!step.included) {
    return (
      <div className="rounded-xl border border-dashed border-border p-3 text-sm text-muted">
        <span className="font-medium text-fg">{step.label}</span> (optional) skipped{step.note ? `: ${step.note}` : "."}
      </div>
    );
  }
  const p = step.place;
  const s = step.screening;
  const evidence = step.evidence[0];
  const book = () => {
    if (!s || context.latitude == null || context.longitude == null) return;
    const date = datePart(step.start);
    if (!date) return;
    const { latitude, longitude } = context;
    start(async () => {
      setBooking(null);
      const link = await getBookingLink({ filmId: s.filmId, cinemaId: s.cinemaId, date, start: s.start, latitude, longitude });
      if (link?.url) {
        setBooking(`Opening ${link.provider ?? "the booking site"}…`);
        window.location.assign(link.url);
      } else {
        setBooking(link?.note ?? "The booking link couldn't be loaded right now. Please try again.");
      }
    });
  };

  return (
    <div className="flex gap-3 rounded-xl border border-border bg-bg p-3">
      <div className="w-16 shrink-0 text-sm font-semibold tabular-nums">
        {step.start ? clock(timePart(step.start)) : <span className="text-xs font-normal text-muted">No time yet</span>}
        {step.end && <span className="block text-xs font-normal text-muted">to {clock(timePart(step.end))}</span>}
      </div>
      <div className="min-w-0 flex-1 space-y-1">
        <p className="text-xs font-medium tracking-wide text-muted uppercase">{step.label}</p>
        {s ? (
          <p className="font-semibold">
            {s.title} <span className="font-normal text-muted">· {s.format}</span>
          </p>
        ) : null}
        {p && (
          <p className={s ? "text-sm" : "font-semibold"}>
            <a href={p.mapsUrl} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
              {p.name} ↗
            </a>
          </p>
        )}
        {p && (
          <p className="text-xs text-muted">
            {[
              p.category,
              p.rating != null ? `★ ${p.rating.toFixed(1)}${p.ratingCount ? ` (${p.ratingCount.toLocaleString("en")})` : ""}` : null,
              p.priceLevel ? "$".repeat(p.priceLevel) : null,
              p.hoursToday ? p.hoursToday.replace(/^[A-Za-z]+:\s*/, "Hours: ") : null,
            ]
              .filter(Boolean)
              .join(" · ")}
          </p>
        )}
        {step.note && <p className="text-xs text-muted">{step.note}</p>}
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 pt-1">
          {s && (
            <button
              type="button"
              onClick={book}
              disabled={pending}
              className="h-9 rounded-lg border border-accent px-3 text-xs font-semibold text-accent hover:bg-accent hover:text-accent-fg disabled:opacity-60"
            >
              {pending ? "Checking…" : `Book on ${evidence?.provider ?? "the provider"} ↗`}
            </button>
          )}
          {evidence && (
            <span className="text-[11px] text-muted">
              From {evidence.provider}, checked {ago(evidence.observedAtUtc, now)}
            </span>
          )}
        </div>
        {booking && <p className="text-xs text-muted">{booking}</p>}
      </div>
    </div>
  );
}

function Summary({
  candidate,
  result,
  country,
  budget,
  signedIn,
  onSave,
}: {
  candidate: ExperienceCandidate;
  result: GenerateResponse;
  country: string;
  budget: number | null;
  signedIn: boolean;
  onSave: (c: ExperienceCandidate) => void;
}) {
  const w = candidate.weather;
  const unit = result.context.distanceUnit;
  const travel = candidate.legs.reduce((sum, l) => sum + l.distanceMeters, 0);
  const hours = candidate.durationMinutes != null ? `${Math.floor(candidate.durationMinutes / 60)} h ${candidate.durationMinutes % 60} min` : null;
  return (
    <div className="space-y-3 rounded-xl border border-border bg-bg p-4 text-sm">
      <div>
        <p className="text-base font-semibold">{candidate.label}</p>
        <p className="text-muted">
          {candidate.start
            ? `${clock(timePart(candidate.start))} – ${clock(timePart(candidate.end))}${hours ? ` · ${hours}` : ""}`
            : "Times to be chosen"}
          {travel > 0 && ` · ${distance(travel, unit)} of travel`}
        </p>
        <p className="text-xs text-muted">
          {result.context.near ?? result.context.city} · {result.context.timeZone.replace(/_/g, " ")} time
        </p>
      </div>

      <div>
        <p className="text-xs font-medium tracking-wide text-muted uppercase">Cost</p>
        <p>
          {candidate.cost.min != null && candidate.cost.max != null
            ? `${candidate.cost.min}–${candidate.cost.max} ${candidate.cost.currency}`
            : "Not published"}
        </p>
        <p className="text-xs text-muted">{candidate.cost.note}</p>
        {budget !== null && !candidate.cost.complete && (
          <p className="mt-1 text-xs text-warn">We can&apos;t confirm it fits your budget: prices aren&apos;t all known.</p>
        )}
      </div>

      {w && (
        <div>
          <p className="text-xs font-medium tracking-wide text-muted uppercase">Weather</p>
          <p>
            {temperature(w.temperatureC, country)} {w.condition} · {w.chanceOfRain}% rain
            {w.sunset && ` · Sunset ${clock(w.sunset)}`}
          </p>
          {w.alerts.map((a) => (
            <p key={a} className="text-xs font-semibold text-warn">
              ⚠️ {a}
            </p>
          ))}
          <p className="text-[11px] text-muted">From {w.provider}</p>
        </div>
      )}

      {candidate.warnings.length > 0 && (
        <ul className="space-y-1 text-xs text-warn">
          {candidate.warnings.map((x) => (
            <li key={x}>⚠ {x}</li>
          ))}
        </ul>
      )}
      {candidate.reasons.length > 0 && (
        <details>
          <summary className="cursor-pointer text-xs font-medium text-accent">Why this plan</summary>
          <ul className="mt-1 list-inside list-disc space-y-0.5 text-xs text-muted">
            {candidate.reasons.map((r) => (
              <li key={r}>{r}</li>
            ))}
          </ul>
        </details>
      )}

      <button
        type="button"
        onClick={() => onSave(candidate)}
        className="hidden h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg hover:opacity-90 lg:block"
      >
        Customise & save
      </button>
      <p className="text-[11px] text-muted">
        Opens the plan builder with these steps.{signedIn ? "" : " You can sign in when you save; the draft is kept."}
      </p>
    </div>
  );
}
