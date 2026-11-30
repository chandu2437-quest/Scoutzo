"use client";

import { useSearchParams } from "next/navigation";
import { useCallback, useEffect, useId, useMemo, useRef, useState } from "react";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import { discoverTrips, type TripDiscovery } from "@/app/actions/trips";
import {
  applyWiden,
  formatDistance,
  formatMoney,
  latestOnly,
  maxDays,
  maxPeople,
  tripSearch,
  type TripLimits,
  type TripMode,
  type TripPrefs,
  type TripSort,
} from "@/lib/trips";
import { BudgetSlider } from "./budget-slider";
import { cached, chip, PlaceCard } from "./idea-places";
import { LoadError } from "./load-error";
import { TripItineraryPanel } from "./trip-itinerary";

type Candidate = TripDiscovery["candidates"][number];
type City = { slug: string; name: string; region: string };
type Mode = { mode: TripMode; label: string; note: string | null };
type Style = { code: string; label: string };

const styleIcon: Record<string, string> = { beach: "🏖️", nature: "🌲", city: "🏙️", mountains: "⛰️", heritage: "🏛️", food: "🍜" };
const itemIcon: Record<string, string> = { travel: "🚗", stay: "🛏️", meal: "🍽️", activity: "📍" };
const missingLabel: Record<string, string> = { stay: "stay", food: "food", activities: "activities", airfare: "airfare", "train fare": "train fare", "tolls and parking": "tolls and parking" };
const sorts: { value: TripSort; label: string }[] = [
  { value: "best", label: "Best match" },
  { value: "travelTime", label: "Travel time" },
  { value: "cost", label: "Cost" },
];
const field = "h-11 rounded-lg border border-border bg-bg px-3 text-sm focus:border-accent";
const perPage = 6;

/**
 * Trip discovery (spec V3 §4–5, flag V3.Trips): compact controls, then destinations at once. From is the viewer's
 * city; To is optional ("Anywhere" lists destinations, a destination shows its outline and places on the same page).
 * Every change searches by itself (our own catalogue, no provider cost), and only the newest answer is shown. The
 * preferences live in the URL, so Back returns to the same list.
 */
export function TripWorkspace({
  initial,
  defaultFrom,
  limits,
  styles,
  modes,
  cities,
  country,
}: {
  initial: TripPrefs;
  defaultFrom: string;
  limits: TripLimits;
  styles: Style[];
  modes: Mode[];
  cities: City[];
  country: string;
}) {
  const id = useId();
  const params = useSearchParams();
  const [prefs, setPrefs] = useState(initial);
  const [fromText, setFromText] = useState(initial.from);
  // The newest answer and the request it answers; while a newer request is out, the old list stays, dimmed.
  const [answer, setAnswer] = useState<{ key: string; value: TripDiscovery | "error" } | null>(null);
  const [shown, setShown] = useState(perPage);
  const [more, setMore] = useState(initial.maxHours !== null || initial.start !== null);
  const [retry, setRetry] = useState(0);
  const latest = useRef(latestOnly());
  const resultsRef = useRef<HTMLDivElement>(null);

  // The destination follows the URL, so the browser's Back button returns from a destination to the list.
  const to = params.get("to");
  const current = useMemo(() => ({ ...prefs, to: to && /^[a-z0-9-]{1,80}$/.test(to) ? to : null }), [prefs, to]);

  const update = useCallback(
    (next: TripPrefs, push = false) => {
      setPrefs(next);
      const query = tripSearch(next, limits, defaultFrom);
      const url = query ? `?${query}` : window.location.pathname;
      if (push) window.history.pushState(null, "", url);
      else window.history.replaceState(null, "", url);
    },
    [limits, defaultFrom],
  );
  const change = (patch: Partial<TripPrefs>) => {
    setShown(perPage);
    update({ ...current, ...patch });
  };
  const open = (slug: string | null) => {
    update({ ...current, to: slug }, true);
    resultsRef.current?.scrollIntoView({ block: "start" });
  };

  const key = `${JSON.stringify(current)}#${retry}`;
  useEffect(() => {
    if (!current.from) return;
    const ticket = latest.current.next();
    // A short pause gathers quick changes (stepping the slider with arrow keys) into one search.
    const timer = setTimeout(() => {
      void discoverTrips(current).then((value) => {
        if (!latest.current.isLatest(ticket)) return; // a newer search is on its way: drop this one
        setAnswer({ key, value: value ?? "error" });
      });
    }, 350);
    return () => clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `key` is `current` by value
  }, [key]);
  const result = current.from ? (answer?.value ?? null) : null;
  const loading = Boolean(current.from) && answer?.key !== key;

  const commitFrom = () => {
    const value = fromText.trim().slice(0, 80);
    if (value && value !== current.from) change({ from: value });
    else setFromText(current.from);
  };

  const data = result === "error" ? null : result;
  const plan = data?.destination ?? null;
  const chosen = current.to ? cities.find((c) => c.slug === current.to) : null;
  const unit = data?.distanceUnit ?? "km";
  const others = (data?.candidates ?? []).filter((c) => c.destination.slug !== current.to);
  const nights = current.days - 1;
  const summary = `${current.days === 1 ? "Day trip" : `${current.days} days`} · ${current.people} ${current.people === 1 ? "person" : "people"} · ${modes.find((m) => m.mode === current.mode)?.label ?? "Any"} · ${formatMoney(current.budget, limits.currency)}`;
  const modeNote = modes.find((m) => m.mode === current.mode)?.note;

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <header>
        <h1 className="text-2xl font-semibold tracking-tight sm:text-3xl">Where to next?</h1>
        <p className="text-sm text-muted">Tell us how long and how much. Leave the destination open and we&apos;ll suggest places.</p>
      </header>

      <form
        aria-label="Trip preferences"
        onSubmit={(e) => e.preventDefault()}
        className="grid grid-cols-[minmax(0,1fr)] gap-3 rounded-2xl border border-border bg-surface p-3 sm:gap-4 sm:p-4 [&>*]:min-w-0"
      >
        <div className="grid grid-cols-2 gap-3">
          <div className="flex min-w-0 flex-col gap-1">
            <label htmlFor={`${id}-from`} className="text-xs font-medium text-muted">
              From
            </label>
            <input
              id={`${id}-from`}
              list={`${id}-cities`}
              value={fromText}
              onChange={(e) => setFromText(e.target.value)}
              onBlur={commitFrom}
              onKeyDown={(e) => e.key === "Enter" && commitFrom()}
              placeholder="Your city"
              autoComplete="off"
              className={`${field} w-full`}
            />
          </div>
          <div className="flex min-w-0 flex-col gap-1">
            <label htmlFor={`${id}-to`} className="text-xs font-medium text-muted">
              To
            </label>
            <select id={`${id}-to`} value={current.to ?? ""} onChange={(e) => open(e.target.value || null)} className={`${field} w-full`}>
              <option value="">Anywhere</option>
              {cities.map((c) => (
                <option key={c.slug} value={c.slug}>
                  {c.name}, {c.region}
                </option>
              ))}
            </select>
          </div>
          <datalist id={`${id}-cities`}>
            {cities.map((c) => (
              <option key={c.slug} value={c.name} />
            ))}
          </datalist>
        </div>

        <div className="flex flex-wrap items-end gap-3">
          <div role="radiogroup" aria-label="How you travel" className="inline-flex rounded-lg border border-border p-0.5">
            {modes.map((m) => (
              <button
                key={m.mode}
                type="button"
                role="radio"
                aria-checked={current.mode === m.mode}
                onClick={() => change({ mode: m.mode })}
                className={`h-10 rounded-md px-3 text-sm font-medium ${current.mode === m.mode ? "bg-accent text-accent-fg" : "text-muted hover:text-fg"}`}
              >
                {m.label}
              </button>
            ))}
          </div>
          <label className="sr-only" htmlFor={`${id}-days`}>
            Days
          </label>
          <select id={`${id}-days`} value={current.days} onChange={(e) => change({ days: Number(e.target.value) })} className={field}>
            {Array.from({ length: maxDays }, (_, i) => i + 1).map((n) => (
              <option key={n} value={n}>
                {n === 1 ? "Day trip" : `${n} days`}
              </option>
            ))}
          </select>
          <label className="sr-only" htmlFor={`${id}-people`}>
            People
          </label>
          <select id={`${id}-people`} value={current.people} onChange={(e) => change({ people: Number(e.target.value) })} className={field}>
            {Array.from({ length: maxPeople }, (_, i) => i + 1).map((n) => (
              <option key={n} value={n}>
                {n === 1 ? "1 person" : `${n} people`}
              </option>
            ))}
          </select>
        </div>
        {modeNote && <p className="-mt-1 text-xs text-muted">{modeNote}</p>}

        <BudgetSlider
          total={current.budget}
          basis={current.basis}
          people={current.people}
          limits={limits}
          onCommit={(budget) => change({ budget })}
          onBasis={(basis) => change({ basis })}
        />

        <div className="-mx-3 flex gap-2 overflow-x-auto px-3 [scrollbar-width:none] sm:mx-0 sm:flex-wrap sm:px-0" role="group" aria-label="Kind of trip">
          <button type="button" aria-pressed={current.styles.length === 0} onClick={() => change({ styles: [] })} className={chip(current.styles.length === 0)}>
            Anything
          </button>
          {styles.map((s) => {
            const on = current.styles.includes(s.code);
            return (
              <button
                key={s.code}
                type="button"
                aria-pressed={on}
                onClick={() => change({ styles: on ? current.styles.filter((x) => x !== s.code) : [...current.styles, s.code] })}
                className={chip(on)}
              >
                <span aria-hidden>{styleIcon[s.code]}</span> {s.label}
              </button>
            );
          })}
        </div>

        <div>
          <button
            type="button"
            aria-expanded={more}
            aria-controls={`${id}-more`}
            onClick={() => setMore((m) => !m)}
            className="h-11 text-sm font-medium text-accent"
          >
            More filters <span aria-hidden>{more ? "▲" : "▼"}</span>
          </button>
          <div id={`${id}-more`} hidden={!more} className="mt-1 flex flex-wrap gap-3 [&[hidden]]:hidden">
            <label className="flex flex-col gap-1 text-xs font-medium text-muted">
              Longest drive each way
              <select
                value={current.maxHours ?? ""}
                onChange={(e) => change({ maxHours: e.target.value ? Number(e.target.value) : null })}
                className={`${field} text-fg`}
              >
                <option value="">Suggested for the days</option>
                {[2, 3, 4, 5, 6, 8, 10, 12].map((h) => (
                  <option key={h} value={h}>
                    {h} hours
                  </option>
                ))}
              </select>
            </label>
            <label className="flex flex-col gap-1 text-xs font-medium text-muted">
              Leaving on (optional)
              <input type="date" value={current.start ?? ""} onChange={(e) => change({ start: e.target.value || null })} className={`${field} text-fg`} />
            </label>
          </div>
        </div>
      </form>

      <div ref={resultsRef} className="flex scroll-mt-20 flex-col gap-4 sm:gap-6" aria-busy={loading}>
        {result === "error" ? (
          <LoadError message="Trips couldn't be loaded right now." onRetry={() => setRetry((n) => n + 1)} />
        ) : !data ? (
          current.from ? (
            <GridSkeleton />
          ) : (
            <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">Type the city you&apos;re starting from to see places you could go.</p>
          )
        ) : !data.origin ? (
          <p role="status" className="rounded-xl border border-border bg-surface p-4 text-sm">
            We couldn&apos;t place &ldquo;{current.from}&rdquo;. Pick a starting city from the list in the From box.
          </p>
        ) : (
          <>
            {current.to &&
              (plan ? (
                <DestinationPlan plan={plan} prefs={current} summary={summary} unit={unit} currency={limits.currency} country={country} nights={nights} onClear={() => open(null)} />
              ) : (
                <GridSkeleton count={1} />
              ))}

            <section aria-labelledby={`${id}-results`} className="space-y-3">
              <div className="flex flex-wrap items-end justify-between gap-2">
                <div className="min-w-0">
                  <h2 id={`${id}-results`} className="text-lg font-semibold tracking-tight">
                    {current.to ? "More destinations" : `${others.length} ${others.length === 1 ? "place" : "places"} from ${data.origin.label}`}
                  </h2>
                  <p className="text-sm text-muted">{summary}</p>
                </div>
                <label className="flex items-center gap-2 text-sm text-muted">
                  Sort
                  <select value={current.sort} onChange={(e) => change({ sort: e.target.value as TripSort })} className={`${field} text-fg`}>
                    {sorts.map((s) => (
                      <option key={s.value} value={s.value}>
                        {s.label}
                      </option>
                    ))}
                  </select>
                </label>
              </div>

              {others.length === 0 ? (
                <div role="status" className="space-y-3 rounded-xl border border-border bg-surface p-4">
                  <p className="text-sm">Nothing fits all of that{chosen ? ` besides ${chosen.name}` : ""}. Widen one thing:</p>
                  <div className="flex flex-wrap gap-2">
                    {data.widen.map((w) => (
                      <button
                        key={w.field}
                        type="button"
                        onClick={() => {
                          setShown(perPage);
                          update(applyWiden(current, w.field, w.value));
                        }}
                        className="h-11 rounded-lg border border-border bg-bg px-4 text-sm font-medium hover:border-accent hover:text-accent"
                      >
                        {w.label}
                      </button>
                    ))}
                  </div>
                </div>
              ) : (
                <>
                  <ul className={`grid gap-3 sm:grid-cols-2 sm:gap-4 lg:grid-cols-3 ${loading ? "opacity-60" : ""}`}>
                    {others.slice(0, shown).map((c) => (
                      <li key={c.destination.slug}>
                        <DestinationCard c={c} unit={unit} currency={limits.currency} nights={nights} onOpen={() => open(c.destination.slug)} />
                      </li>
                    ))}
                  </ul>
                  {others.length > shown && (
                    <button
                      type="button"
                      onClick={() => setShown(others.length)}
                      className="mx-auto flex h-11 w-fit items-center rounded-full border border-border bg-surface px-5 text-sm font-medium hover:border-accent hover:text-accent"
                    >
                      Show {others.length - shown} more
                    </button>
                  )}
                </>
              )}
            </section>

            {data.nearMisses.length > 0 && (
              <section aria-labelledby={`${id}-near`} className="space-y-3">
                <div>
                  <h2 id={`${id}-near`} className="text-lg font-semibold tracking-tight">
                    Just outside your limits
                  </h2>
                  <p className="text-sm text-muted">These miss one thing you asked for. Each says what.</p>
                </div>
                <ul className="grid gap-3 sm:grid-cols-2 sm:gap-4 lg:grid-cols-3">
                  {data.nearMisses
                    .filter((c) => c.destination.slug !== current.to)
                    .map((c) => (
                      <li key={c.destination.slug}>
                        <DestinationCard c={c} unit={unit} currency={limits.currency} nights={nights} onOpen={() => open(c.destination.slug)} />
                      </li>
                    ))}
                </ul>
              </section>
            )}

            <details className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
              <summary className="cursor-pointer font-medium text-fg">How these are worked out</summary>
              <ul className="mt-2 list-disc space-y-1 pl-5">
                {data.assumptions.map((a) => (
                  <li key={a}>{a}</li>
                ))}
              </ul>
            </details>
          </>
        )}
      </div>
    </div>
  );
}

function GridSkeleton({ count = 6 }: { count?: number }) {
  return (
    <ul aria-hidden className="grid gap-3 sm:grid-cols-2 sm:gap-4 lg:grid-cols-3">
      {Array.from({ length: count }, (_, i) => (
        <li key={i} className="h-64 animate-pulse rounded-2xl bg-surface-2" />
      ))}
    </ul>
  );
}

/** What is known about the money, in words: an estimate where there is one, and the rest named as not priced. */
function CostLines({ c, currency, nights }: { c: Candidate; currency: string; nights: number }) {
  return (
    <div className="space-y-0.5 text-sm">
      {c.costs.map((x) => (
        <p key={x.component} title={x.basis}>
          <span className="capitalize">{x.component}</span> about{" "}
          <span className="font-medium tabular-nums">
            {x.low === x.high ? formatMoney(x.low, currency) : `${formatMoney(x.low, currency)}–${formatMoney(x.high, currency)}`}
          </span>{" "}
          <span className="text-muted">(estimate)</span>
        </p>
      ))}
      {c.leftAfterKnownCosts != null && (
        <p className="text-muted">
          Leaves about <span className="tabular-nums">{formatMoney(c.leftAfterKnownCosts, currency)}</span>
          {c.leftPerPersonPerNight != null && nights > 0 ? ` (${formatMoney(c.leftPerPersonPerNight, currency)} a person a night)` : ""} for the rest
        </p>
      )}
      <p className="text-muted">Not priced yet: {c.missing.map((m) => missingLabel[m] ?? m).join(", ")}</p>
    </div>
  );
}

function DestinationCard({ c, unit, currency, nights, onOpen }: { c: Candidate; unit: string; currency: string; nights: number; onOpen: () => void }) {
  const d = c.destination;
  return (
    <article className="flex h-full flex-col overflow-hidden rounded-2xl border border-border bg-surface">
      <div aria-hidden className="flex aspect-[16/7] items-center justify-center gap-2 bg-gradient-to-br from-accent/20 via-surface-2 to-surface-2 text-4xl">
        {d.styles.slice(0, 3).map((s) => (
          <span key={s}>{styleIcon[s] ?? "📍"}</span>
        ))}
      </div>
      <div className="flex flex-1 flex-col gap-2 p-4">
        <div>
          <h3 className="text-base font-semibold">{d.name}</h3>
          <p className="text-sm text-muted">
            {d.region} · {formatDistance(c.travel.distanceKm, unit)} away
          </p>
        </div>
        <p className="text-sm">{d.summary}</p>
        <ul className="flex flex-wrap gap-1.5" aria-label="Why it fits">
          {c.reasons.map((r) => (
            <li key={r} className="rounded-full bg-accent/12 px-2 py-0.5 text-xs font-medium text-accent">
              {r}
            </li>
          ))}
        </ul>
        <p className="text-sm font-medium">{c.travel.label}</p>
        {c.tradeOffs.map((t) => (
          <p key={t.code} className="rounded-lg border border-warn-border bg-warn-bg px-2.5 py-1.5 text-sm text-warn">
            {t.message}
          </p>
        ))}
        <CostLines c={c} currency={currency} nights={nights} />
        <button type="button" onClick={onOpen} className="mt-auto h-11 rounded-lg bg-accent px-4 text-sm font-medium text-accent-fg">
          View trip<span className="sr-only"> to {d.name}</span>
        </button>
      </div>
    </article>
  );
}

const placeTabs = [
  { key: "do", label: "Things to do", category: "activities", query: "things to do" },
  { key: "food", label: "Food", category: "restaurants", query: null },
  { key: "stay", label: "Stay", category: "activities", query: "hotels" },
] as const;

/**
 * One destination on the same page: how it fits, a day-by-day outline (kinds of things, never venues or times) and
 * real places there from the places provider. One provider search per tab, only when the tab is opened, kept in this
 * browser tab's memory.
 */
function DestinationPlan({
  plan,
  prefs,
  summary,
  unit,
  currency,
  country,
  nights,
  onClear,
}: {
  plan: NonNullable<TripDiscovery["destination"]>;
  prefs: TripPrefs;
  summary: string;
  unit: string;
  currency: string;
  country: string;
  nights: number;
  onClear: () => void;
}) {
  const c = plan.candidate;
  const d = c.destination;
  const [tab, setTab] = useState<(typeof placeTabs)[number]["key"]>("do");
  const [loaded, setLoaded] = useState<{ key: string; value: BrowsePlacesResponse | null } | null>(null);
  const [again, setAgain] = useState(0);
  const spec = placeTabs.find((t) => t.key === tab)!;
  const placesKey = `trip2:${plan.searchArea}:${spec.key}:${again}`;
  const places = loaded?.key === placesKey ? loaded.value : "loading";

  useEffect(() => {
    let live = true;
    void cached(placesKey, () =>
      browsePlaces({ category: spec.category, kind: null, query: spec.query, area: plan.searchArea, city: null, latitude: null, longitude: null }),
    ).then((value) => live && setLoaded({ key: placesKey, value }));
    return () => {
      live = false;
    };
  }, [placesKey, plan.searchArea, spec]);

  return (
    <section aria-labelledby="trip-destination" className="space-y-4">
      <div className="overflow-hidden rounded-2xl border border-border bg-surface">
        <div aria-hidden className="flex h-24 items-center justify-center gap-3 bg-gradient-to-br from-accent/25 via-surface-2 to-surface-2 text-5xl sm:h-32">
          {d.styles.slice(0, 3).map((s) => (
            <span key={s}>{styleIcon[s] ?? "📍"}</span>
          ))}
        </div>
        <div className="grid gap-4 p-4 lg:grid-cols-[minmax(0,1fr)_20rem]">
          <div className="min-w-0 space-y-2">
            <div className="flex flex-wrap items-start justify-between gap-2">
              <div>
                <h2 id="trip-destination" className="text-xl font-semibold tracking-tight sm:text-2xl">
                  {d.name}
                </h2>
                <p className="text-sm text-muted">
                  {d.region} · {summary}
                </p>
              </div>
              <button type="button" onClick={onClear} className="h-11 rounded-lg border border-border px-4 text-sm font-medium hover:border-accent hover:text-accent">
                Change destination
              </button>
            </div>
            <p>{d.summary}</p>
            <ul className="flex flex-wrap gap-1.5" aria-label="Why it fits">
              {c.reasons.map((r) => (
                <li key={r} className="rounded-full bg-accent/12 px-2 py-0.5 text-xs font-medium text-accent">
                  {r}
                </li>
              ))}
            </ul>
            {c.tradeOffs.map((t) => (
              <p key={t.code} className="rounded-lg border border-warn-border bg-warn-bg px-2.5 py-1.5 text-sm text-warn">
                {t.message}
              </p>
            ))}
          </div>
          <aside aria-label="Getting there and costs" className="space-y-2 rounded-xl border border-border bg-bg p-3">
            <p className="text-sm font-medium">{c.travel.label}</p>
            <p className="text-sm text-muted">
              {c.travel.roadKm != null
                ? `${formatDistance(Number(c.travel.roadKm), unit)} by road${c.travel.routeProvider ? ` (${c.travel.routeProvider} route)` : ""}`
                : `${formatDistance(c.travel.distanceKm, unit)} in a straight line`}{" "}
              · {nights === 0 ? "day trip" : nights === 1 ? "1 night" : `${nights} nights`}
            </p>
            {c.travel.mode === "fly" && d.airport && (
              <p className="text-sm text-muted">
                Fly into {d.airport.name} ({d.airport.code}), about {formatDistance(Number(d.airport.km), unit)} from {d.name} in a straight line. Check which
                airlines fly there.
              </p>
            )}
            {c.travel.searchUrl && (
              <a href={c.travel.searchUrl} target="_blank" rel="noreferrer" className="inline-flex h-11 items-center text-sm font-medium text-accent underline">
                Check flights on Google Flights ↗
              </a>
            )}
            <CostLines c={c} currency={currency} nights={nights} />
          </aside>
        </div>
      </div>

      {/* Keyed by the trip itself, so a different trip starts from its outline again; the budget alone doesn't re-plan. */}
      <TripItineraryPanel
        key={[prefs.from, prefs.to, prefs.days, prefs.people, prefs.mode, prefs.start, prefs.maxHours, prefs.styles.join(",")].join("|")}
        prefs={prefs}
        destination={d.name}
        unit={unit}
        outline={
          <div className="space-y-2">
            <h3 className="text-lg font-semibold tracking-tight">Trip outline</h3>
            <p className="text-sm text-muted">The shape of the trip. Pick the places below; nothing is booked.</p>
            <ol className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
              {plan.outline.map((day) => (
                <li key={day.day} className="rounded-xl border border-border bg-surface p-3">
                  <p className="text-xs font-semibold tracking-wide text-accent uppercase">Day {day.day}</p>
                  <p className="font-medium">{day.title}</p>
                  <ul className="mt-2 space-y-1.5 text-sm">
                    {day.items.map((item, i) => (
                      <li key={i} className="flex gap-2">
                        <span aria-hidden>{itemIcon[item.kind] ?? "•"}</span>
                        <span>{item.label}</span>
                      </li>
                    ))}
                  </ul>
                </li>
              ))}
            </ol>
          </div>
        }
      />

      <div className="space-y-3">
        <div role="tablist" aria-label={`Places in ${d.name}`} className="flex gap-2 overflow-x-auto [scrollbar-width:none]">
          {placeTabs.map((t) => (
            <button key={t.key} type="button" role="tab" aria-selected={tab === t.key} onClick={() => setTab(t.key)} className={`${chip(tab === t.key)} h-11`}>
              {t.label}
            </button>
          ))}
        </div>
        <div role="tabpanel" aria-label={spec.label}>
          {places === "loading" ? (
            <ul aria-hidden className="grid grid-cols-2 gap-3 sm:grid-cols-3 sm:gap-4 lg:grid-cols-4">
              {Array.from({ length: 4 }, (_, i) => (
                <li key={i} className="h-48 animate-pulse rounded-xl bg-surface-2" />
              ))}
            </ul>
          ) : places === null ? (
            <LoadError message={`${spec.label} in ${d.name} couldn't be loaded.`} onRetry={() => setAgain((n) => n + 1)} />
          ) : places.places.length === 0 ? (
            <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
              {places.note ?? (places.available ? `Nothing found in ${d.name}.` : "Places aren't available right now.")}
            </p>
          ) : (
            <>
              <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 sm:gap-4 lg:grid-cols-4">
                {places.places.slice(0, 8).map((p) => (
                  <li key={p.place.externalId}>
                    <PlaceCard item={p} country={country} />
                  </li>
                ))}
              </ul>
              {places.provider && <p className="mt-2 text-xs text-muted">Results from {places.provider}. No prices or availability are shown for stays.</p>}
            </>
          )}
        </div>
      </div>
    </section>
  );
}
