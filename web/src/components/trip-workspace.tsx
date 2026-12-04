"use client";

import { track } from "@/components/usage-tracker";
import Image from "next/image";
import { useSearchParams } from "next/navigation";
import { useCallback, useEffect, useId, useMemo, useRef, useState } from "react";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import { discoverTrips, tripFares, tripStayPrices, type TripDiscovery, type TripFaresAnswer, type TripStayPricesAnswer } from "@/app/actions/trips";
import {
  applyWiden,
  formatDistance,
  formatMoney,
  latestOnly,
  maxDays,
  maxPeople,
  tripSearch,
  tripTime,
  type TripLimits,
  type TripMode,
  type TripPrefs,
  type TripSort,
} from "@/lib/trips";
import type { TripItinerary } from "@/lib/trip-itinerary";
import { flightTime, legTimes, matchHotelPrice, stopsLabel } from "@/lib/trip-prices";
import { distanceText, metersBetween } from "@/lib/workspace";
import { carLinks, datesLabel, daysBetween, flightLinks, hotelLinks, returnDate, tripDates, type OutLink, type TripDates } from "@/lib/trip-links";
import { BudgetSlider } from "./budget-slider";
import { DateTimeInput } from "./date-time-input";
import { cached, chip, PlaceCard } from "./idea-places";
import { LoadError } from "./load-error";
import { TripItineraryPanel } from "./trip-itinerary";
import { ExternalIcon } from "@/components/icons";

type Candidate = TripDiscovery["candidates"][number];
type City = { slug: string; name: string; region: string; airport: string | null };
type Mode = { mode: TripMode; label: string; note: string | null };
type Style = { code: string; label: string };
/** Which prices a provider supplies in the viewer's country (none: the page only links out). */
type PriceSupport = { flights: boolean; hotels: boolean };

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
 * The form is a draft: changing anything offers "Search again", and the results stay as they were until then. Only the
 * newest answer is shown. The searched preferences live in the URL, so Back returns to the same list.
 */
export function TripWorkspace({
  initial,
  defaultFrom,
  limits,
  styles,
  modes,
  cities,
  country,
  prices,
}: {
  prices: PriceSupport;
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
  // Today on this device, for the date pickers (no past dates) and for sending dates to booking sites.
  const [today] = useState(() => {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, "0")}-${String(now.getDate()).padStart(2, "0")}`;
  });
  // The newest answer and the request it answers; while a newer request is out, the old list stays, dimmed.
  const [answer, setAnswer] = useState<{ key: string; value: TripDiscovery | "error" } | null>(null);
  const [shown, setShown] = useState(perPage);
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
  // What is being edited in the form, kept only while it belongs to the search on screen: any applied change (a card
  // opened, a widen tap, Back) starts the form again from what was searched.
  const currentKey = JSON.stringify(current);
  const [edits, setEdits] = useState<{ base: string; value: TripPrefs } | null>(null);
  const draft = edits?.base === currentKey ? edits.value : current;
  const dirty = JSON.stringify(draft) !== currentKey;
  const edit = (patch: Partial<TripPrefs>) => setEdits({ base: currentKey, value: { ...draft, ...patch } });
  const searchAgain = () => {
    if (!dirty || !draft.from.trim()) return;
    const next = { ...draft, from: draft.from.trim() };
    setShown(perPage);
    setEdits(null);
    update(next, next.to !== current.to);
    if (next.to !== current.to) resultsRef.current?.scrollIntoView({ block: "start" });
  };
  const open = (slug: string | null) => {
    setEdits(null);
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
        if (value) track(current.to ? "trip_opened" : "trip_searched", "trips");
        setAnswer({ key, value: value ?? "error" });
      });
    }, 350);
    return () => clearTimeout(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps -- `key` is `current` by value
  }, [key]);
  const result = current.from ? (answer?.value ?? null) : null;
  const loading = Boolean(current.from) && answer?.key !== key;

  const data = result === "error" ? null : result;
  const plan = data?.destination ?? null;
  const chosen = current.to ? cities.find((c) => c.slug === current.to) : null;
  const unit = data?.distanceUnit ?? "km";
  const others = (data?.candidates ?? []).filter((c) => c.destination.slug !== current.to);
  const nights = current.days - 1;
  const summary = `${current.days === 1 ? "Day trip" : `${current.days} days`} · ${current.people} ${current.people === 1 ? "person" : "people"} · ${modes.find((m) => m.mode === current.mode)?.label ?? "Any"} · ${formatMoney(current.budget, limits.currency)}`;
  const modeNote = modes.find((m) => m.mode === draft.mode)?.note;
  const dates = tripDates(current.start, current.days, today);
  const fromCode = cities.find((c) => c.name.toLowerCase() === current.from.trim().toLowerCase())?.airport ?? null;
  const returning = draft.start ? returnDate(draft.start, draft.days) : "";

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <header>
        <h1 className="text-gradient w-fit text-2xl font-bold tracking-tight sm:text-3xl">Where to next?</h1>
        <p className="text-sm text-muted">Tell us how long and how much. Leave the destination open and we&apos;ll suggest places.</p>
      </header>

      <form
        aria-label="Trip preferences"
        onSubmit={(e) => {
          e.preventDefault();
          searchAgain();
        }}
        className="grid grid-cols-[minmax(0,1fr)] gap-3 rounded-2xl border border-border bg-surface p-3 [&>*]:min-w-0"
      >
        <div className="grid grid-cols-2 gap-x-3 gap-y-2 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-[minmax(0,1.2fr)_minmax(0,1.2fr)_auto_auto_auto_auto_4.5rem_4.5rem]">
          <div className="flex min-w-0 flex-col gap-1">
            <label htmlFor={`${id}-from`} className="text-xs font-medium text-muted">
              From
            </label>
            <input
              id={`${id}-from`}
              list={`${id}-cities`}
              value={draft.from}
              onChange={(e) => edit({ from: e.target.value.slice(0, 80) })}
              placeholder="Your city"
              autoComplete="off"
              className={`${field} w-full`}
            />
          </div>
          <div className="flex min-w-0 flex-col gap-1">
            <label htmlFor={`${id}-to`} className="text-xs font-medium text-muted">
              To
            </label>
            <select id={`${id}-to`} value={draft.to ?? ""} onChange={(e) => edit({ to: e.target.value || null })} className={`${field} w-full`}>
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
          <div className="flex min-w-0 flex-col gap-1 xl:min-w-40">
            <label htmlFor={`${id}-start`} className="text-xs font-medium text-muted">
              Leaving
            </label>
            <DateTimeInput
              id={`${id}-start`}
              type="date"
              min={today}
              value={draft.start ?? ""}
              onChange={(e) => edit({ start: e.target.value || null })}
              className={`${field} w-full`}
            />
          </div>
          <div className="flex min-w-0 flex-col gap-1 xl:min-w-36">
            <label htmlFor={`${id}-leave`} className="text-xs font-medium text-muted">
              Leave at
            </label>
            <DateTimeInput
              id={`${id}-leave`}
              type="time"
              min="03:00"
              max="20:00"
              step={300}
              value={draft.leave ?? ""}
              onChange={(e) => edit({ leave: e.target.value ? tripTime(e.target.value, "leave") : null })}
              aria-describedby={`${id}-times`}
              className={`${field} w-full`}
            />
          </div>
          <div className="flex min-w-0 flex-col gap-1 xl:min-w-40">
            <label htmlFor={`${id}-end`} className="text-xs font-medium text-muted">
              Returning
            </label>
            <DateTimeInput
              id={`${id}-end`}
              type="date"
              min={draft.start ?? today}
              max={draft.start ? returnDate(draft.start, maxDays) : undefined}
              value={returning}
              disabled={!draft.start}
              title={draft.start ? undefined : "Pick a leaving date first"}
              onChange={(e) => {
                // The two dates set the trip's length; one outside 1–14 days is left as it was.
                const days = draft.start ? daysBetween(draft.start, e.target.value) : null;
                if (days) edit({ days });
              }}
              className={`${field} w-full disabled:opacity-60`}
            />
          </div>
          <div className="flex min-w-0 flex-col gap-1 xl:min-w-36">
            <label htmlFor={`${id}-back`} className="text-xs font-medium text-muted">
              Home by
            </label>
            <DateTimeInput
              id={`${id}-back`}
              type="time"
              min="06:00"
              step={300}
              value={draft.back ?? ""}
              onChange={(e) => edit({ back: e.target.value ? tripTime(e.target.value, "back") : null })}
              aria-describedby={`${id}-times`}
              className={`${field} w-full`}
            />
          </div>
          <NumberField id={`${id}-days`} label="Days" value={draft.days} min={1} max={maxDays} onChange={(days) => edit({ days })} />
          <NumberField id={`${id}-people`} label="People" value={draft.people} min={1} max={maxPeople} onChange={(people) => edit({ people })} />
        </div>

        <p id={`${id}-times`} className="-mt-1 text-xs text-muted">
          Leave at and Home by are optional and shape a drive: without them the plan leaves at 8 am. Leave between 3 am and 8 pm.
        </p>

        <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
          <div role="radiogroup" aria-label="How you travel" className="inline-flex rounded-lg border border-border p-0.5">
            {modes.map((m) => (
              <button
                key={m.mode}
                type="button"
                role="radio"
                aria-checked={draft.mode === m.mode}
                onClick={() => edit({ mode: m.mode })}
                className={`h-10 rounded-md px-3 text-sm font-medium ${draft.mode === m.mode ? "bg-accent text-accent-fg" : "text-muted hover:text-fg"}`}
              >
                {m.label}
              </button>
            ))}
          </div>
          <label className="flex items-center gap-2 text-xs font-medium text-muted">
            Longest drive each way
            <select
              value={draft.maxHours ?? ""}
              onChange={(e) => edit({ maxHours: e.target.value ? Number(e.target.value) : null })}
              className={`${field} h-10 text-fg`}
            >
              <option value="">Suggested for the days</option>
              {[2, 3, 4, 5, 6, 8, 10, 12].map((h) => (
                <option key={h} value={h}>
                  {h} hours
                </option>
              ))}
            </select>
          </label>
          {modeNote && <p className="basis-full text-xs text-muted">{modeNote}</p>}
        </div>

        <BudgetSlider
          total={draft.budget}
          basis={draft.basis}
          people={draft.people}
          limits={limits}
          onCommit={(budget) => edit({ budget })}
          onBasis={(basis) => edit({ basis })}
        />

        <div className="-mx-3 flex gap-2 overflow-x-auto px-3 [scrollbar-width:none] sm:mx-0 sm:flex-wrap sm:px-0" role="group" aria-label="Kind of trip">
          <button type="button" aria-pressed={draft.styles.length === 0} onClick={() => edit({ styles: [] })} className={chip(draft.styles.length === 0)}>
            Anything
          </button>
          {styles.map((s) => {
            const on = draft.styles.includes(s.code);
            return (
              <button
                key={s.code}
                type="button"
                aria-pressed={on}
                onClick={() => edit({ styles: on ? draft.styles.filter((x) => x !== s.code) : [...draft.styles, s.code] })}
                className={chip(on)}
              >
                <span aria-hidden>{styleIcon[s.code]}</span> {s.label}
              </button>
            );
          })}
        </div>

        {dirty && (
          <div role="status" className="flex flex-wrap items-center gap-2 rounded-xl border border-accent/40 bg-accent/5 p-2">
            <p className="min-w-0 flex-1 px-1 text-sm">
              {draft.from.trim() ? "You changed the search. The results below are for the earlier one." : "Type the city you're starting from."}
            </p>
            <button type="button" onClick={() => setEdits(null)} className="h-11 rounded-lg border border-border bg-bg px-4 text-sm font-medium hover:border-accent hover:text-accent">
              Undo changes
            </button>
            <button type="submit" disabled={!draft.from.trim()} className="h-11 rounded-lg bg-accent px-5 text-sm font-semibold text-accent-fg disabled:opacity-50">
              Search again
            </button>
          </div>
        )}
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
                <DestinationPlan
                  plan={plan}
                  prefs={current}
                  summary={summary}
                  unit={unit}
                  currency={limits.currency}
                  country={country}
                  prices={prices}
                  nights={nights}
                  dates={dates}
                  fromCode={fromCode}
                  fromLabel={data.origin.label}
                  onClear={() => open(null)}
                />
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
                  <select
                    value={current.sort}
                    onChange={(e) => {
                      // Sorting is about the results, so it applies at once (and unsaved form changes go with it).
                      setShown(perPage);
                      setEdits(null);
                      update({ ...current, sort: e.target.value as TripSort });
                    }}
                    className={`${field} text-fg`}
                  >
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
                          setEdits(null);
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

/** A small whole-number box (days, people): typed freely, kept within its range, restored if left empty. */
function NumberField({ id, label, value, min, max, onChange }: { id: string; label: string; value: number; min: number; max: number; onChange: (value: number) => void }) {
  const [text, setText] = useState<string | null>(null);
  return (
    <div className="flex min-w-0 flex-col gap-1">
      <label htmlFor={id} className="text-xs font-medium text-muted">
        {label}
      </label>
      <input
        id={id}
        type="number"
        inputMode="numeric"
        min={min}
        max={max}
        step={1}
        value={text ?? value}
        onChange={(e) => {
          setText(e.target.value);
          const n = Number(e.target.value);
          if (/^\d{1,3}$/.test(e.target.value) && n >= min && n <= max) onChange(n);
        }}
        onBlur={() => setText(null)}
        aria-describedby={`${id}-range`}
        className={`${field} w-full tabular-nums`}
      />
      <span id={`${id}-range`} className="sr-only">
        {min} to {max}
      </span>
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
  prices,
  nights,
  dates,
  fromCode,
  fromLabel,
  onClear,
}: {
  prices: PriceSupport;
  /** The trip's dates when a leaving date is set (sent to booking sites); null otherwise. */
  dates: TripDates | null;
  /** The starting city's airport code, when the city is in the catalogue. */
  fromCode: string | null;
  fromLabel: string;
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
  // From the suggested plan, once it arrives: which hotel it stays at and the places it visits (for "near" on each hotel).
  const [planned, setPlanned] = useState<{ stayId: string | null; stops: NearbyStop[] } | null>(null);
  const onPlanned = useCallback((it: TripItinerary) => {
    const seen = new Set<string>();
    const stops = it.days
      .flatMap((day) => day.items)
      .filter((i) => i.place && (i.kind === "activity" || i.kind === "meal") && !seen.has(i.place.placeId) && seen.add(i.place.placeId))
      .map((i) => ({ name: i.place!.name, latitude: i.place!.latitude, longitude: i.place!.longitude }));
    setPlanned({ stayId: it.stay?.placeId ?? null, stops });
  }, []);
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
            <CostLines c={c} currency={currency} nights={nights} />
          </aside>
        </div>
      </div>

      {/* Keyed by the trip itself, so a different trip starts from its outline again; the budget alone doesn't re-plan. */}
      <TripItineraryPanel
        key={[prefs.from, prefs.to, prefs.days, prefs.people, prefs.mode, prefs.start, prefs.leave, prefs.back, prefs.maxHours, prefs.styles.join(",")].join("|")}
        prefs={prefs}
        destination={d.name}
        unit={unit}
        dates={dates}
        onPlanned={onPlanned}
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

      <TripBooking
        key={plan.searchArea}
        area={plan.searchArea}
        slug={d.slug}
        currency={currency}
        prices={prices}
        name={d.name}
        region={d.region}
        airport={d.airport?.code ?? null}
        mode={c.travel.mode}
        from={prefs.from}
        fromCode={fromCode}
        fromLabel={fromLabel}
        dates={dates}
        people={prefs.people}
        country={country}
        unit={unit}
        recommendedId={planned?.stayId ?? null}
        stops={planned?.stops ?? []}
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
              {places.provider && <p className="mt-2 text-xs text-muted">Results from {places.provider}.</p>}
            </>
          )}
        </div>
      </div>
    </section>
  );
}

const outLink = "inline-flex h-9 items-center rounded-lg border border-border bg-bg px-3 text-sm font-medium text-accent hover:border-accent";

function OutLinks({ links, about }: { links: OutLink[]; about: string }) {
  return (
    <span className="flex flex-wrap gap-2">
      {links.map((l) => (
        <a key={l.site} href={l.href} target="_blank" rel="noopener noreferrer" className={outLink}>
          {l.label} <ExternalIcon />
          <span className="sr-only">
            : {about} (opens {l.site})
          </span>
        </a>
      ))}
    </span>
  );
}

type NearbyStop = { name: string; latitude: number; longitude: number };

const firstHotels = 5;

/**
 * Where to stay and how to get there, on the destination itself: real hotels from the places provider (one search, kept
 * in this tab's memory) and links to the sites that sell rooms, flights and rental cars, carrying the trip's dates and
 * party. Where a price provider is switched on for the country, fares and nightly hotel prices are fetched when the
 * traveller asks for them (a billed search each) and shown as found, with their source and time; otherwise no price
 * is shown here and the price is the one the site shows.
 */
function TripBooking({
  area,
  slug,
  currency,
  prices,
  name,
  region,
  airport,
  mode,
  from,
  fromCode,
  fromLabel,
  dates,
  people,
  country,
  unit,
  recommendedId,
  stops,
}: {
  slug: string;
  currency: string;
  prices: PriceSupport;
  unit: string;
  /** The hotel the suggested plan stays at, shown first and marked. */
  recommendedId: string | null;
  /** Places the suggested plan visits, to say what is near each hotel (straight-line, no extra searches). */
  stops: NearbyStop[];
  area: string;
  name: string;
  region: string;
  airport: string | null;
  mode: string;
  from: string;
  fromCode: string | null;
  fromLabel: string;
  dates: TripDates | null;
  people: number;
  country: string;
}) {
  const [again, setAgain] = useState(0);
  const key = `trip2:${area}:stay:${again}`;
  const [loaded, setLoaded] = useState<{ key: string; value: BrowsePlacesResponse | null } | null>(null);
  const [all, setAll] = useState(false);
  useEffect(() => {
    let live = true;
    void cached(key, () => browsePlaces({ category: "activities", kind: null, query: "hotels", area, city: null, latitude: null, longitude: null })).then(
      (value) => live && setLoaded({ key, value }),
    );
    return () => {
      live = false;
    };
  }, [key, area]);
  const hotels = loaded?.key === key ? loaded.value : "loading";
  const place = `${name}, ${region}`;
  const loadedHotels = hotels && hotels !== "loading" ? hotels.places : [];
  // The plan's hotel first; the rest in the provider's order.
  const list = [...loadedHotels.filter((h) => h.place.externalId === recommendedId), ...loadedHotels.filter((h) => h.place.externalId !== recommendedId)];
  const near = (h: { latitude: number | null; longitude: number | null }) =>
    h.latitude == null || h.longitude == null
      ? []
      : stops
          .map((s) => ({ name: s.name, meters: metersBetween({ latitude: h.latitude!, longitude: h.longitude! }, s) }))
          .sort((a, b) => a.meters - b.meters)
          .slice(0, 2);
  const flying = mode === "fly";
  // Prices are fetched only when asked for: each search is a billed request to the price provider.
  const [stay, setStay] = useState<TripStayPricesAnswer | "loading" | "failed" | null>(null);
  const [fares, setFares] = useState<TripFaresAnswer | "loading" | "failed" | null>(null);
  const nightsAway = dates && dates.end > dates.start;
  const canPriceStay = prices.hotels && dates && nightsAway;
  const canPriceFlights = prices.flights && flying && airport && fromCode && fromCode !== airport && dates;
  const loadStay = () => {
    if (!dates) return;
    setStay("loading");
    void tripStayPrices(slug, dates.start, dates.end, people).then((a) => setStay(a ?? "failed"));
  };
  const loadFares = () => {
    if (!dates || !fromCode || !airport) return;
    setFares("loading");
    void tripFares(fromCode, airport, dates.start, dates.end).then((a) => setFares(a ?? "failed"));
  };
  const pricedHotels = stay && typeof stay === "object" && stay.available ? stay.hotels : [];
  const priceOf = (h: { name: string; latitude: number | null; longitude: number | null }) => matchHotelPrice(h, pricedHotels);
  const matchedNames = new Set(loadedHotels.map((h) => priceOf(h.place)?.name).filter(Boolean));
  const otherPriced = pricedHotels.filter((p) => !matchedNames.has(p.name)).slice(0, 5);
  const foundAt = (iso: string | null) => (iso ? new Date(iso).toLocaleTimeString([], { hour: "numeric", minute: "2-digit" }) : null);

  return (
    <section aria-labelledby="trip-book" className="space-y-3">
      <div>
        <h3 id="trip-book" className="text-lg font-semibold tracking-tight">
          Stay and getting there
        </h3>
        <p className="text-sm text-muted">
          {dates
            ? `Links open each site for ${datesLabel(dates)} and ${people} ${people === 1 ? "person" : "people"}.`
            : "Pick a leaving date above and search again to check prices for your dates."}{" "}
          {canPriceStay || canPriceFlights
            ? "Prices you ask for here are the ones a price search found; they change often, so the price on the site is the one that counts. Nothing is booked here."
            : "Prices, availability and check-in and check-out times are on those sites: Scoutzo doesn't have live prices yet and nothing is booked here."}
        </p>
      </div>
      <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_20rem]">
        <div className="min-w-0 space-y-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <h4 className="font-medium">Hotels in {name}</h4>
            <span className="flex flex-wrap items-center gap-2">
              {canPriceStay && stay === null && (
                <button type="button" onClick={loadStay} className="inline-flex h-9 items-center rounded-lg border border-accent/40 bg-accent/8 px-3 text-sm font-medium text-accent hover:border-accent">
                  Show prices for your dates
                </button>
              )}
              <OutLinks links={hotelLinks(null, place, dates, people)} about={`all hotels in ${name}`} />
            </span>
          </div>
          {stay === "loading" && <p role="status" className="text-sm text-muted">Looking up prices for your dates…</p>}
          {(stay === "failed" || (stay && typeof stay === "object" && !stay.available)) && (
            <p role="status" className="rounded-lg border border-border bg-surface p-2 text-sm text-muted">
              Prices aren&apos;t available right now. The links open the booking sites, which show them.
            </p>
          )}
          {stay && typeof stay === "object" && stay.available && (
            <p role="status" className="rounded-lg border border-border bg-surface p-2 text-xs text-muted">
              {stay.hotels.length === 0 ? "No prices were found for these dates. " : ""}
              Lowest price a night for {stay.nights} {stay.nights === 1 ? "night" : "nights"}, {stay.adults} {stay.adults === 1 ? "adult" : "adults"}, {stay.rooms}{" "}
              {stay.rooms === 1 ? "room" : "rooms"}
              {stay.priceNote ? ` (${stay.priceNote.toLowerCase()})` : ""}. Found {foundAt(stay.retrievedAt) ? `at ${foundAt(stay.retrievedAt)} ` : ""}on {stay.provider}
              {stay.complete ? "" : "; the search was still running, so some may be missing"}. Prices change often: check the site before you book.
            </p>
          )}
          {hotels === "loading" ? (
            <ul aria-hidden className="grid gap-2">
              {Array.from({ length: 3 }, (_, i) => (
                <li key={i} className="h-20 animate-pulse rounded-xl bg-surface-2" />
              ))}
            </ul>
          ) : hotels === null ? (
            <LoadError message={`Hotels in ${name} couldn't be loaded.`} onRetry={() => setAgain((n) => n + 1)} />
          ) : list.length === 0 ? (
            <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
              {hotels.available ? `No hotels found in ${name}. The links above search the booking sites directly.` : "Hotels aren't available right now. The links above search the booking sites directly."}
            </p>
          ) : (
            <>
              <ul className="grid gap-2" aria-label={`Hotels in ${name}`}>
                {(all ? list : list.slice(0, firstHotels)).map(({ place: h }) => (
                  <li key={h.externalId} className="flex items-center gap-3 rounded-xl border border-border bg-surface p-2">
                    <div className="relative size-16 shrink-0 overflow-hidden rounded-lg bg-surface-2">
                      {h.photo && <Image src={`/place-photo?name=${encodeURIComponent(h.photo.name)}`} alt="" fill sizes="64px" className="object-cover" unoptimized />}
                    </div>
                    <div className="min-w-0 flex-1 space-y-1">
                      <p className="truncate text-sm font-medium">
                        {h.name}
                        {h.externalId === recommendedId && (
                          <span className="ml-2 rounded-full bg-accent/12 px-2 py-0.5 text-xs font-medium text-accent">In the suggested plan</span>
                        )}
                      </p>
                      <p className="truncate text-xs text-muted">
                        {[
                          h.category,
                          h.rating ? `★ ${h.rating.toFixed(1)}${h.ratingCount ? ` (${h.ratingCount.toLocaleString("en")})` : ""}` : null,
                        ]
                          .filter(Boolean)
                          .join(" · ")}
                      </p>
                      {priceOf(h) && (
                        <p className="text-sm">
                          <span className="font-semibold tabular-nums">{formatMoney(priceOf(h)!.perNight, currency)}</span>
                          <span className="text-muted"> a night{priceOf(h)!.seller ? ` on ${priceOf(h)!.seller}` : ""}</span>
                        </p>
                      )}
                      {near(h).length > 0 && (
                        <p className="text-xs text-muted">
                          Near in the plan:{" "}
                          {near(h)
                            .map((n) => `${n.name} (${distanceText(n.meters, unit === "mi" ? "miles" : "km")})`)
                            .join(", ")}{" "}
                          · straight line
                        </p>
                      )}
                      <span className="flex flex-wrap gap-2">
                        <OutLinks links={hotelLinks(h.name, place, dates, people)} about={`${h.name} prices`} />
                        <a href={h.sourceUrl} target="_blank" rel="noopener noreferrer" className={outLink}>
                          Map <ExternalIcon />
                          <span className="sr-only">: {h.name} on Google Maps</span>
                        </a>
                      </span>
                    </div>
                  </li>
                ))}
              </ul>
              {!all && list.length > firstHotels && (
                <button type="button" onClick={() => setAll(true)} className="h-11 rounded-lg border border-border px-4 text-sm hover:border-accent hover:text-accent">
                  Show {list.length - firstHotels} more hotels
                </button>
              )}
              {hotels.provider && <p className="text-[11px] text-muted">Hotels from {hotels.provider}. The links open the booking sites.</p>}
              {otherPriced.length > 0 && (
                <div className="space-y-2 pt-1">
                  <h5 className="text-sm font-medium">More hotels with a price for your dates</h5>
                  <ul className="grid gap-1" aria-label={`More hotels in ${name} with prices`}>
                    {otherPriced.map((p) => (
                      <li key={p.name} className="flex flex-wrap items-baseline justify-between gap-x-3 rounded-lg border border-border bg-surface px-3 py-2 text-sm">
                        <span className="min-w-0">
                          <span className="font-medium">{p.name}</span>
                          <span className="text-xs text-muted">
                            {[p.stars ? `${p.stars}-star` : null, p.rating ? `${p.rating.toFixed(1)}/10${p.reviews ? ` (${p.reviews.toLocaleString("en")})` : ""}` : null]
                              .filter(Boolean)
                              .map((t) => ` · ${t}`)
                              .join("")}
                          </span>
                        </span>
                        <span>
                          <span className="font-semibold tabular-nums">{formatMoney(p.perNight, currency)}</span>
                          <span className="text-xs text-muted"> a night{p.seller ? ` on ${p.seller}` : ""}</span>
                        </span>
                      </li>
                    ))}
                  </ul>
                </div>
              )}
            </>
          )}
        </div>
        <aside aria-label="Flights and cars" className="h-fit space-y-3 rounded-xl border border-border bg-surface p-3">
          {flying && airport && (
            <div className="space-y-1">
              <h4 className="font-medium">
                Flights to {name} ({airport})
              </h4>
              <OutLinks links={flightLinks(from, fromCode, airport, dates, people, country)} about={`flights to ${airport}`} />
              {canPriceFlights && fares === null && (
                <button type="button" onClick={loadFares} className="mt-1 inline-flex h-9 items-center rounded-lg border border-accent/40 bg-accent/8 px-3 text-sm font-medium text-accent hover:border-accent">
                  Check fares for your dates
                </button>
              )}
              {fares === "loading" && <p role="status" className="text-sm text-muted">Looking up fares…</p>}
              {(fares === "failed" || (fares && typeof fares === "object" && !fares.available)) && (
                <p role="status" className="text-sm text-muted">Fares aren&apos;t available right now. The links above show them.</p>
              )}
              {fares && typeof fares === "object" && fares.available && (
                <div className="space-y-2 pt-1">
                  {fares.fares.length === 0 ? (
                    <p role="status" className="text-sm text-muted">No fares were found for these dates.</p>
                  ) : (
                    <ul className="grid gap-2" aria-label={`Fares from ${fromCode} to ${airport}`}>
                      {fares.fares.map((f, i) => (
                        <li key={i} className="rounded-lg border border-border bg-bg p-2">
                          <p className="text-sm">
                            <span className="font-semibold tabular-nums">{formatMoney(f.price, fares.currency ?? currency)}</span>
                            <span className="text-xs text-muted"> an adult{f.legs.length > 1 ? ", there and back" : ", one way"}</span>
                          </p>
                          {f.legs.map((l, j) => (
                            <p key={j} className="text-xs text-muted">
                              {l.from} → {l.to} · {legTimes(l.departs, l.arrives)} · {flightTime(l.minutes)} · {stopsLabel(l.stops)}
                              {l.airlines.length > 0 ? ` · ${l.airlines.join(", ")}` : ""}
                            </p>
                          ))}
                        </li>
                      ))}
                    </ul>
                  )}
                  <p role="status" className="text-[11px] text-muted">
                    Cheapest economy fares for one adult; times are local to each airport. Found {foundAt(fares.retrievedAt) ? `at ${foundAt(fares.retrievedAt)} ` : ""}on{" "}
                    {fares.provider}
                    {fares.complete ? "" : "; the search was still running, so cheaper ones may exist"}. Fares change often and bags or seats may cost extra: check
                    the site before you book.
                  </p>
                </div>
              )}
            </div>
          )}
          <div className="space-y-1">
            <h4 className="font-medium">{flying ? `Rental car in ${name}` : `Rental car from ${fromLabel}`}</h4>
            <p className="text-xs text-muted">{flying ? "For getting around once you land." : "If you'd rather not take your own car."}</p>
            <OutLinks links={carLinks(flying ? place : fromLabel, dates, country)} about="rental cars" />
          </div>
        </aside>
      </div>
    </section>
  );
}
