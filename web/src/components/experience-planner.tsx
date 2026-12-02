"use client";

import { track } from "@/components/usage-tracker";
import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useId, useRef, useState, useTransition } from "react";
import {
  findAlternatives,
  generateExperience,
  type CandidateStep,
  type ExperienceCandidate,
  type GenerateResponse,
  type PlanPreferences,
  type StepAlternative,
} from "@/app/actions/experiences";
import { getBookingLink } from "@/app/actions/showtimes";
import { Poster, isTmdbPath, tmdbSrc } from "@/components/poster";
import {
  applyAlternative,
  candidateToDraft,
  clock,
  datePart,
  distance,
  handoffKey,
  legSource,
  legText,
  stopsFor,
  temperature,
  timePart,
} from "@/lib/experience-plan";
import { newKey } from "@/lib/plan-builder";
import { ExternalIcon } from "@/components/icons";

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
  films = [],
  genres = [],
  initial = {},
}: {
  /** At-home movie night: genres to choose from (catalog genre codes). */
  genres?: Choice[];
  /** Dinner & a movie: films showing nearby (the provider's now-showing list), plus one asked for by a link. */
  films?: { id: string; title: string }[];
  /** Choices from a link (`?plan=1&date=…&start=…&title=…&people=…`); `autoStart` plans at once. */
  initial?: { date?: string | null; start?: string | null; titleId?: string | null; people?: number | null; autoStart?: boolean };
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
    date: dates.some((d) => d.value === initial.date) ? initial.date! : (dates[0]?.value ?? null),
    start: initial.start ?? null,
    partySize: initial.people ?? defaultPeople,
    budget: null,
    mode: "car",
    cuisine: null,
    titleId: initial.titleId ?? null,
    genre: null,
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
  // One draft id per candidate and venues: saving the same itinerary twice makes one plan; a changed one is a new plan.
  const draftIds = useRef(new Map<string, string>());
  // Steps changed by the person ("Change"), per candidate; the rest of each candidate is untouched.
  const [edits, setEdits] = useState<Record<string, ExperienceCandidate>>({});
  const [undo, setUndo] = useState<{ before: ExperienceCandidate; text: string } | null>(null);
  // What the shown answer was planned with (changes reuse it, not unsubmitted form edits).
  const [asked, setAsked] = useState<PlanPreferences | null>(null);

  const memoKey = JSON.stringify({ ...prefs, budgetText });
  // Re-render each minute so "checked … ago" and the expiry stay honest.
  useEffect(() => {
    if (!result) return;
    const t = setInterval(() => setNow(Date.now()), 60000);
    return () => clearInterval(t);
  }, [result]);

  const sectionRef = useRef<HTMLElement>(null);
  /** The choices in the address, so a plan can be shared or reloaded (replaceState: no new history entry, no server render). */
  const syncUrl = (p: PlanPreferences) => {
    try {
      const url = new URL(window.location.href);
      url.searchParams.set("plan", "1");
      const set = (k: string, v: string | null) => (v ? url.searchParams.set(k, v) : url.searchParams.delete(k));
      set("date", p.date);
      set("start", p.start);
      set("title", p.titleId);
      set("people", String(p.partySize));
      url.hash = "plan";
      window.history.replaceState(window.history.state, "", url);
    } catch {}
  };
  const budgetInvalid = budgetText.trim() !== "" && !(Number(budgetText) > 0);
  const currencySymbol = country === "IN" ? "₹" : "$";

  const generate = (next: PlanPreferences = prefs) => {
    if (budgetInvalid) return;
    const id = ++request.current;
    setError(null);
    setWaiting(true);
    const body = { ...next, budget: budgetText.trim() === "" ? null : Number(budgetText) };
    const key = JSON.stringify({ ...next, budgetText });
    syncUrl(next);
    start(async () => {
      const answer = await generateExperience(body);
      if (id !== request.current) return; // cancelled or superseded
      setWaiting(false);
      if (answer.ok) {
        track("idea_planned");
        memory.set(key, { at: Date.now(), data: answer.data });
        setResult(answer.data);
        setAsked(body);
        setEdits({});
        setUndo(null);
        setSelected(0);
        setNow(Date.now());
      } else {
        setError({ text: answer.error, retry: answer.retry });
      }
    });
  };

  useEffect(() => {
    const hit = memory.get(memoKey);
    if (hit && Date.now() - hit.at < memoryMs && !result) {
      // Restored from this tab's memory after Back; not derived state.
      // eslint-disable-next-line react-hooks/set-state-in-effect
      setResult(hit.data);
      setAsked(JSON.parse(memoKey) as PlanPreferences);
    } else if (initial.autoStart) {
      // Opened from a "Plan it" link: the tap was the request.
      generate();
    }
    if (initial.autoStart) sectionRef.current?.scrollIntoView({ block: "start" });
    // Only on mount: later changes wait for "Plan it".
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const cancel = () => {
    request.current++;
    setWaiting(false);
  };

  const save = (candidate: ExperienceCandidate) => {
    if (!result) return;
    const signature = `${candidate.id}:${candidate.steps.map((st) => (st.included ? (st.place?.externalId ?? st.key) : "-")).join("|")}`;
    let draftId = draftIds.current.get(signature);
    if (!draftId) {
      draftId = newKey();
      draftIds.current.set(signature, draftId);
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
    track("plan_started");
    router.push("/plans/new?handoff=1");
  };

  const original = result?.candidates[selected] ?? null;
  const candidate = original ? (edits[original.id] ?? original) : null;
  const apply = (alternative: StepAlternative) => {
    if (!candidate) return;
    const label = candidate.steps.find((st) => st.key === alternative.step.key)?.label ?? "Stop";
    setUndo({ before: candidate, text: `${label} changed to ${alternative.step.place?.name ?? "another place"}.` });
    setEdits((e) => ({ ...e, [candidate.id]: applyAlternative(candidate, alternative) }));
  };
  const preferred = cuisines.filter((c) => favouriteCuisines.includes(c.code));
  const others = cuisines.filter((c) => !favouriteCuisines.includes(c.code));

  return (
    <section
      ref={sectionRef}
      id="plan"
      aria-labelledby={`${formId}-title`}
      className="scroll-mt-20 space-y-4 rounded-2xl border border-border bg-surface p-4 sm:p-5"
    >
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
        {films.length > 0 && (
          <Field label="Movie">
            <select
              value={prefs.titleId ?? ""}
              onChange={(e) => setPrefs({ ...prefs, titleId: e.target.value || null })}
              className="h-11 w-full rounded-lg border border-border bg-bg px-2 text-sm"
            >
              <option value="">{template.atHome ? "Popular films streaming" : "Most popular nearby"}</option>
              {films.map((f) => (
                <option key={f.id} value={f.id}>
                  {f.title}
                </option>
              ))}
            </select>
          </Field>
        )}
        {template.atHome && genres.length > 0 && !prefs.titleId && (
          <Field label="Genre">
            <select
              value={prefs.genre ?? ""}
              onChange={(e) => setPrefs({ ...prefs, genre: e.target.value || null })}
              className="h-11 w-full rounded-lg border border-border bg-bg px-2 text-sm"
            >
              <option value="">Any</option>
              {genres.map((g) => (
                <option key={g.code} value={g.code}>
                  {g.name}
                </option>
              ))}
            </select>
          </Field>
        )}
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
          <p className="text-xs text-muted">
            {template.atHome
              ? "Films streaming in your country, from JustWatch. Nothing is played, bought or saved until you choose."
              : "Real places, open hours and travel times. Nothing is booked or saved until you choose."}
          </p>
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
            <button type="button" onClick={() => generate()} className="h-11 rounded-lg border border-border px-3 font-semibold">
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
          onRefresh={() => generate()}
          onTomorrow={
            dates[1] && prefs.date === dates[0]?.value
              ? () => {
                  const next = { ...prefs, date: dates[1].value, start: null };
                  setPrefs(next);
                  generate(next);
                }
              : null
          }
          now={now}
          asked={asked}
          onApply={apply}
          undo={undo}
          onUndo={() => {
            if (!undo) return;
            setEdits((e) => ({ ...e, [undo.before.id]: undo.before }));
            setUndo(null);
          }}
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
  asked,
  onApply,
  undo,
  onUndo,
  onTomorrow,
}: {
  /** Set when the answer is for today and tomorrow is in range: one tap to plan tomorrow instead. */
  onTomorrow: (() => void) | null;
  asked: PlanPreferences | null;
  onApply: (a: StepAlternative) => void;
  undo: { before: ExperienceCandidate; text: string } | null;
  onUndo: () => void;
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
        {/* The note already gives the reason; the list adds only when there is none. */}
        {!result.note && <MissingList missing={result.missing} />}
        {/* Another day can't bring showtimes or events that aren't connected here. */}
        {onTomorrow && !result.missing.some((m) => m === "screenings" || m === "events") && (
          <button type="button" onClick={onTomorrow} className="h-11 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90">
            Try tomorrow
          </button>
        )}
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
        <div className="min-w-0 space-y-2">
          {undo && undo.before.id === candidate.id && (
            <div role="status" className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-border bg-bg p-3 text-sm">
              <span>{undo.text} Your other stops stayed as they were.</span>
              <button type="button" onClick={onUndo} className="h-9 rounded-lg border border-border px-3 font-semibold">
                Undo
              </button>
            </div>
          )}
          <Timeline
            candidate={candidate}
            result={result}
            now={now}
            change={asked && !ideaOnly && !expired && stopsFor(candidate) ? { asked, onApply } : null}
          />
        </div>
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

type ChangeOptions = { asked: PlanPreferences; onApply: (a: StepAlternative) => void };

function Timeline({
  candidate,
  result,
  now,
  change,
}: {
  candidate: ExperienceCandidate;
  result: GenerateResponse;
  now: number;
  /** Set when stops can be changed (a timed, current plan). */
  change: ChangeOptions | null;
}) {
  const unit = result.context.distanceUnit;
  const legs = new Map(candidate.legs.map((l) => [l.to, l]));
  const [changing, setChanging] = useState<string | null>(null);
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
            <StepCard
              step={step}
              context={result.context}
              now={now}
              onChange={change && step.kind === "place" ? () => setChanging(changing === step.key ? null : step.key) : null}
              changing={changing === step.key}
            />
            {change && changing === step.key && (
              <Alternatives
                key={`${candidate.id}-${step.key}`}
                candidate={candidate}
                step={step}
                change={change}
                unit={unit}
                onDone={() => setChanging(null)}
              />
            )}
          </li>
        );
      })}
    </ol>
  );
}

function StepCard({
  step,
  context,
  now,
  onChange,
  changing,
}: {
  step: CandidateStep;
  context: GenerateResponse["context"];
  now: number;
  onChange: (() => void) | null;
  changing: boolean;
}) {
  const [booking, setBooking] = useState<string | null>(null);
  const [pending, start] = useTransition();
  if (!step.included) {
    return (
      <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-dashed border-border p-3 text-sm text-muted">
        <span>
          <span className="font-medium text-fg">{step.label}</span> (optional) skipped{step.note ? `: ${step.note}` : "."}
        </span>
        {onChange && (
          <button type="button" onClick={onChange} aria-expanded={changing} className="h-9 rounded-lg border border-border px-3 text-xs font-semibold text-fg hover:border-accent">
            {changing ? "Close" : `Look for ${step.label.toLowerCase()}`}
          </button>
        )}
      </div>
    );
  }
  const p = step.place;
  const s = step.screening;
  const film = step.streaming ?? null;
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
        {step.kind === "atHome" && !step.note && <p className="text-sm text-muted">At home</p>}
        {film && <StreamingFilm film={film} />}
        {s ? (
          <p className="font-semibold">
            {s.title} <span className="font-normal text-muted">· {s.format}</span>
          </p>
        ) : null}
        {p && (
          <p className={s ? "text-sm" : "font-semibold"}>
            <a href={p.mapsUrl} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
              {p.name} <ExternalIcon />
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
              {pending ? "Checking…" : <>Book on {evidence?.provider ?? "the provider"} <ExternalIcon /></>}
            </button>
          )}
          {onChange && (
            <button
              type="button"
              onClick={onChange}
              aria-expanded={changing}
              className="h-9 rounded-lg border border-border px-3 text-xs font-semibold hover:border-accent"
            >
              {changing ? "Close" : "Change"}
            </button>
          )}
          {film && evidence?.sourceUrl && (
            <a
              href={evidence.sourceUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-flex h-9 items-center rounded-lg border border-accent px-3 text-xs font-semibold text-accent hover:bg-accent hover:text-accent-fg"
            >
              Where to watch <ExternalIcon />
            </a>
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

const accessVerb: Record<string, string> = { subscription: "Stream", free: "Free", ads: "Free with ads", rent: "Rent", buy: "Buy" };

/** The film for a night in: poster, facts, and the services it's on in the country (logos from the feed; no prices). */
function StreamingFilm({ film }: { film: NonNullable<CandidateStep["streaming"]> }) {
  const groups = Object.entries(
    film.offers.reduce<Record<string, typeof film.offers>>((all, o) => ({ ...all, [o.access]: [...(all[o.access] ?? []), o] }), {}),
  );
  return (
    <div className="flex gap-3">
      <Link href={`/title/${film.titleId}`} className="w-12 shrink-0" aria-label={`${film.title}: details`}>
        <Poster id={film.titleId} title={film.title} path={film.posterPath} sizes="48px" />
      </Link>
      <div className="min-w-0 space-y-1">
        <p className="font-semibold">
          <Link href={`/title/${film.titleId}`} className="hover:text-accent">
            {film.title}
          </Link>
        </p>
        <p className="text-xs text-muted">
          {[
            film.year,
            film.runtimeMinutes ? `${Math.floor(film.runtimeMinutes / 60)} h ${film.runtimeMinutes % 60} min` : null,
            film.rating > 0 ? `★ ${film.rating.toFixed(1)} TMDB` : null,
          ]
            .filter(Boolean)
            .join(" · ")}
        </p>
        {groups.map(([access, offers]) => (
          <p key={access} className="flex flex-wrap items-center gap-1.5 text-xs">
            <span className="font-medium">{accessVerb[access] ?? access}:</span>
            {offers.slice(0, 5).map((o) => (
              <span
                key={o.provider}
                className={`inline-flex items-center gap-1 rounded-md py-0.5 pr-1.5 pl-0.5 ${o.yours ? "bg-accent/15 font-semibold text-accent ring-1 ring-accent/40" : "bg-surface-2"}`}
              >
                {isTmdbPath(o.logoPath) ? (
                  <span className="relative size-5 overflow-hidden rounded">
                    <Image src={tmdbSrc("logo", o.logoPath)} alt="" fill sizes="20px" className="object-cover" />
                  </span>
                ) : null}
                {o.provider}
                {o.yours && <span className="font-normal">· yours</span>}
              </span>
            ))}
            {offers.length > 5 && <span className="text-muted">+{offers.length - 5} more</span>}
          </p>
        ))}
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

/**
 * Other venues for one stop, the rest of the plan locked: up to five at a time, each timed to fit, with travel in and out.
 * "Show other options" asks again without the ones already shown.
 */
function Alternatives({
  candidate,
  step,
  change,
  unit,
  onDone,
}: {
  candidate: ExperienceCandidate;
  step: CandidateStep;
  change: ChangeOptions;
  unit: string;
  onDone: () => void;
}) {
  const [list, setList] = useState<StepAlternative[] | null>(null);
  const [note, setNote] = useState<string | null>(null);
  const [shown, setShown] = useState<string[]>([]);
  const [pending, start] = useTransition();

  const load = (exclude: string[]) => {
    const stops = stopsFor(candidate);
    if (!stops) return;
    start(async () => {
      const answer = await findAlternatives({
        templateSlug: change.asked.templateSlug,
        stepKey: step.key,
        mode: change.asked.mode,
        cuisine: change.asked.cuisine,
        stops,
        exclude,
      });
      if (answer.ok) {
        setList(answer.data.alternatives);
        setNote(answer.data.note ?? null);
        setShown([...exclude, ...answer.data.alternatives.map((a) => a.step.place?.externalId).filter((x): x is string => !!x)]);
      } else {
        setList([]);
        setNote(answer.error);
      }
    });
  };
  // Loads once when opened (the panel is keyed per candidate and step).
  const started = useRef(false);
  useEffect(() => {
    if (started.current) return;
    started.current = true;
    load([]);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return (
    <div className="space-y-2 rounded-xl border border-accent/40 bg-accent/5 p-3" aria-busy={pending}>
      <p className="text-sm font-semibold">
        Other {step.label.toLowerCase()} options{" "}
        <span className="font-normal text-muted">· your other stops stay as they are</span>
      </p>
      {pending && <p className="text-sm text-muted" role="status">Looking for places that are open and fit…</p>}
      {!pending && list && list.length === 0 && <p className="text-sm text-muted">{note ?? "Nothing else fits right now."}</p>}
      {!pending && list && list.length > 0 && (
        <ul className="space-y-2">
          {list.map((a) => {
            const p = a.step.place;
            return (
              <li key={p?.externalId ?? a.step.key} className="flex flex-wrap items-start justify-between gap-2 rounded-lg border border-border bg-bg p-3 text-sm">
                <div className="min-w-0 space-y-0.5">
                  <p className="font-semibold">
                    {clock(timePart(a.step.start))}–{clock(timePart(a.step.end))} ·{" "}
                    {p ? (
                      <a href={p.mapsUrl} target="_blank" rel="noopener noreferrer" className="hover:text-accent">
                        {p.name} <ExternalIcon />
                      </a>
                    ) : (
                      a.step.label
                    )}
                  </p>
                  {p && (
                    <p className="text-xs text-muted">
                      {[p.category, p.rating != null ? `★ ${p.rating.toFixed(1)}` : null, p.priceLevel ? "$".repeat(p.priceLevel) : null]
                        .filter(Boolean)
                        .join(" · ")}
                    </p>
                  )}
                  <p className="text-xs text-muted">
                    {[a.legIn ? `${legText(a.legIn, unit)} there` : null, a.legOut ? `${legText(a.legOut, unit)} to the next stop` : null]
                      .filter(Boolean)
                      .join(" · ")}
                  </p>
                  {a.warnings.map((w) => (
                    <p key={w} className="text-xs text-warn">
                      ⚠ {w}
                    </p>
                  ))}
                </div>
                <button
                  type="button"
                  onClick={() => {
                    change.onApply(a);
                    onDone();
                  }}
                  className="h-9 shrink-0 rounded-lg bg-accent px-3 text-xs font-semibold text-accent-fg hover:opacity-90"
                >
                  Use this
                </button>
              </li>
            );
          })}
        </ul>
      )}
      <div className="flex flex-wrap gap-2">
        {!pending && list && list.length > 0 && (
          <button type="button" onClick={() => load(shown)} className="h-9 rounded-lg border border-border px-3 text-xs font-semibold hover:border-accent">
            Show other options
          </button>
        )}
        <button type="button" onClick={onDone} className="h-9 rounded-lg px-3 text-xs text-muted hover:text-fg">
          Close
        </button>
      </div>
    </div>
  );
}
