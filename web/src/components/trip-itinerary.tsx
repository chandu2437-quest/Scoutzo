"use client";

import { track } from "@/components/usage-tracker";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState, type ReactNode } from "react";
import { planTrip } from "@/app/actions/trips";
import { handoffKey } from "@/lib/experience-plan";
import {
  clock,
  costText,
  dayLabel,
  isLocked,
  itineraryToDraft,
  legText,
  noPicks,
  priceText,
  replacePick,
  staySlot,
  toggleLock,
  unpriced,
  type ItineraryItem,
  type Picks,
  type TripItinerary,
  type TripPlace,
} from "@/lib/trip-itinerary";
import { hotelLinks, type TripDates } from "@/lib/trip-links";
import { formatMoney, latestOnly, type TripPrefs } from "@/lib/trips";
import { LoadError } from "./load-error";
import { ExternalIcon } from "@/components/icons";

const kindIcon: Record<string, string> = { travel: "🚗", stay: "🛏️", meal: "🍽️", activity: "📍", free: "☕" };
const button = "inline-flex h-11 items-center rounded-lg border border-border px-3 text-sm font-medium hover:border-accent hover:text-accent";
const primary = "inline-flex h-11 items-center justify-center rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60";

function facts(place: TripPlace): string {
  return [
    place.category,
    place.rating != null ? `★ ${Number(place.rating).toFixed(1)}${place.ratingCount ? ` (${Number(place.ratingCount).toLocaleString("en-US")})` : ""}` : null,
    priceText(place),
  ]
    .filter(Boolean)
    .join(" · ");
}

/**
 * The suggested plan for the chosen destination (spec V3 §6): built as soon as the destination opens (owner's decision,
 * 2026-11-30; it searches the places provider, and the API keeps a destination's places in memory). Day tabs and a timeline with times, real places, the hop from the previous stop, Replace (other places for
 * that slot) and Lock; the stay with other choices; the cost breakdown, where anything without a source reads "Not
 * priced yet"; and "Save as a plan", which hands the days to the Plan Builder. Picks live in this component and travel
 * with each request; nothing is stored until the plan is saved. Only the newest answer is shown.
 */
export function TripItineraryPanel({
  prefs,
  destination,
  unit,
  outline,
  dates,
  onPlanned,
}: {
  prefs: TripPrefs;
  destination: string;
  unit: string;
  /** The trip's outline, shown while the plan is being built (and if it can't be). */
  outline: ReactNode;
  /** The trip's dates when a leaving date is set, for the stay's price links. */
  dates: TripDates | null;
  /** Told each time a plan arrives, so the page can mark the suggested stay and what is near each hotel. */
  onPlanned?: (itinerary: TripItinerary) => void;
}) {
  const router = useRouter();
  const latest = useRef(latestOnly());
  const [itinerary, setItinerary] = useState<TripItinerary | null>(null);
  const [state, setState] = useState<"idle" | "loading" | "error">("loading");
  const [picks, setPicks] = useState<Picks>(noPicks);
  const [day, setDay] = useState(1);
  const [open, setOpen] = useState<string | null>(null);
  const [details, setDetails] = useState(false);

  const run = (next: Picks) => {
    const ticket = latest.current.next();
    setPicks(next);
    setState("loading");
    setOpen(null);
    void planTrip(prefs, next.choices, next.avoid).then((value) => {
      if (!latest.current.isLatest(ticket)) return;
      if (value) {
        setItinerary(value);
        onPlanned?.(value);
      }
      setState(value ? "idle" : "error");
    });
  };

  // The first plan, once, when the destination opens (this component is keyed by the trip).
  const started = useRef(false);
  useEffect(() => {
    if (started.current) return;
    started.current = true;
    const ticket = latest.current.next();
    void planTrip(prefs, noPicks.choices, noPicks.avoid).then((value) => {
      if (!latest.current.isLatest(ticket)) return;
      if (value) {
        setItinerary(value);
        onPlanned?.(value);
      }
      setState(value ? "idle" : "error");
    });
    // eslint-disable-next-line react-hooks/exhaustive-deps -- once per trip
  }, []);

  const save = () => {
    if (!itinerary) return;
    try {
      localStorage.setItem(handoffKey, JSON.stringify(itineraryToDraft(itinerary, prefs.budget, unit)));
    } catch {
      return;
    }
    track("plan_started", "trips");
    router.push("/plans/new?handoff=1");
  };

  if (!itinerary) {
    return (
      <div className="space-y-4" aria-busy={state === "loading"}>
        {state === "error" ? (
          <LoadError message="The suggested plan couldn't be built right now." onRetry={() => run(picks)} />
        ) : (
          <p role="status" className="rounded-2xl border border-border bg-surface p-4 text-sm text-muted">
            Building a suggested plan for {destination}: the journey, a stay, meals and sights with times…
          </p>
        )}
        {outline}
      </div>
    );
  }

  const days = itinerary.days;
  const shown = days.find((d) => d.day === day) ?? days[0];
  const last = days[days.length - 1];
  const missing = unpriced(itinerary.costs);
  const known = itinerary.knownLow != null && itinerary.knownHigh != null ? { low: Number(itinerary.knownLow), high: Number(itinerary.knownHigh) } : null;
  // Only what is known can be compared: above for certain when even the low end is, possibly when only the high end is.
  // The journey in one line: when to leave and when you'd arrive, from the plan's own travel steps.
  const out = days[0].items.find((i) => i.kind === "travel");
  const back = [...last.items].reverse().find((i) => i.kind === "travel");
  const journey = [
    out?.start && out.end ? `Leave ${clock(out.start)} ${dayLabel(itinerary.startDate)}, arrive about ${clock(out.end)}` : out?.title,
    back && back !== out ? (back.start && back.end ? `head home ${clock(back.start)} ${dayLabel(last.date)}, back about ${clock(back.end)}` : back.title) : null,
  ].filter(Boolean);
  const overBudget = known && known.low > prefs.budget;
  const mayBeOver = known && !overBudget && known.high > prefs.budget;

  return (
    <section aria-labelledby="trip-itinerary" aria-busy={state === "loading"} className="space-y-3">
      <div className="flex flex-wrap items-end justify-between gap-2">
        <div className="min-w-0">
          <h3 id="trip-itinerary" className="text-lg font-semibold tracking-tight">
            Suggested plan
          </h3>
          <p className="text-sm text-muted">
            {days.length === 1 ? dayLabel(itinerary.startDate) : `${dayLabel(itinerary.startDate)} to ${dayLabel(last.date)}`}
            {itinerary.startDateAssumed && " (no date chosen: the next Saturday)"} · {itinerary.people} {itinerary.people === 1 ? "person" : "people"}
            {state === "loading" && " · updating…"}
          </p>
          {journey.length > 0 && <p className="text-sm font-medium">{journey.join(" · ")}</p>}
          <p className="text-xs text-muted">Our suggestion from real places and their hours. Replace or lock anything; nothing is booked.</p>
        </div>
        <button type="button" onClick={save} className={primary}>
          Save as a plan
        </button>
      </div>

      {state === "error" && <LoadError message="That change couldn't be made right now." onRetry={() => run(picks)} />}
      {itinerary.warnings.length > 0 && (
        <ul aria-label="Things to check" className="space-y-1.5">
          {itinerary.warnings.map((w) => (
            <li key={w} className="rounded-lg border border-warn-border bg-warn-bg px-2.5 py-1.5 text-sm text-warn">
              {w}
            </li>
          ))}
        </ul>
      )}

      <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_20rem]">
        <div className="min-w-0 space-y-3">
          <div role="tablist" aria-label="Days" className="flex gap-2 overflow-x-auto [scrollbar-width:none]">
            {days.map((d) => (
              <button
                key={d.day}
                type="button"
                role="tab"
                id={`trip-day-${d.day}`}
                aria-selected={d.day === shown.day}
                aria-controls="trip-day-panel"
                onClick={() => {
                  setDay(d.day);
                  setOpen(null);
                }}
                className={`h-11 shrink-0 rounded-full border px-4 text-sm font-medium ${
                  d.day === shown.day ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent hover:text-accent"
                }`}
              >
                Day {d.day}
                <span className="ml-1.5 font-normal">{dayLabel(d.date).split(" ").slice(0, 2).join(" ")}</span>
              </button>
            ))}
          </div>

          <div role="tabpanel" id="trip-day-panel" aria-labelledby={`trip-day-${shown.day}`} className="rounded-2xl border border-border bg-surface p-3 sm:p-4">
            <p className="mb-2 text-sm font-medium">
              {shown.title} · {dayLabel(shown.date)}
            </p>
            <ol className="space-y-0">
              {shown.items.map((item) => (
                <Line
                  key={item.slot}
                  item={item}
                  unit={unit}
                  locked={isLocked(picks, item)}
                  open={open === item.slot}
                  busy={state === "loading"}
                  onToggle={() => setOpen(open === item.slot ? null : item.slot)}
                  onLock={() => item.place && setPicks(toggleLock(picks, item.slot, item.place.placeId))}
                  onReplace={(id) => run(replacePick(picks, item.slot, id, item.place?.placeId ?? null))}
                />
              ))}
            </ol>
          </div>
          {itinerary.placesSource && <p className="text-xs text-muted">Places and opening hours from {itinerary.placesSource}.</p>}
        </div>

        <aside aria-label="Stay and costs" className="space-y-3 lg:sticky lg:top-20 lg:self-start">
          {days.length > 1 && (
            <div className="space-y-2 rounded-2xl border border-border bg-surface p-3">
              <p className="text-xs font-semibold tracking-wide text-accent uppercase">Stay · {days.length - 1 === 1 ? "1 night" : `${days.length - 1} nights`}</p>
              {itinerary.stay ? (
                <>
                  <p className="font-medium">{itinerary.stay.name}</p>
                  <p className="text-sm text-muted">{facts(itinerary.stay) || itinerary.stay.address}</p>
                  <p className="text-sm text-muted">
                    Check-in is planned for 3 pm, a common time. The hotel&apos;s own check-in and check-out times, price and availability
                    aren&apos;t known to us: check them on a booking site{dates ? " for your dates" : ""}.
                  </p>
                  <div className="flex flex-wrap gap-2">
                    {hotelLinks(itinerary.stay.name, `${itinerary.destination.name}, ${itinerary.destination.region}`, dates, itinerary.people).map((l) => (
                      <a key={l.site} href={l.href} target="_blank" rel="noopener noreferrer" className={button}>
                        {l.label} <ExternalIcon /><span className="sr-only">: {itinerary.stay!.name} prices</span>
                      </a>
                    ))}
                    <a href={itinerary.stay.mapsUrl} target="_blank" rel="noreferrer" className={button}>
                      View on the map <ExternalIcon />
                    </a>
                    {itinerary.stayOptions.length > 0 && (
                      <button type="button" aria-expanded={open === staySlot} onClick={() => setOpen(open === staySlot ? null : staySlot)} className={button}>
                        Change stay
                      </button>
                    )}
                  </div>
                  {open === staySlot && (
                    <ul aria-label="Other stays" className="space-y-1.5">
                      {itinerary.stayOptions.map((s) => (
                        <li key={s.placeId}>
                          <button
                            type="button"
                            disabled={state === "loading"}
                            onClick={() => run(replacePick(picks, staySlot, s.placeId, null))}
                            className="flex min-h-11 w-full flex-col items-start rounded-lg border border-border px-3 py-1.5 text-left text-sm hover:border-accent"
                          >
                            <span className="font-medium">{s.name}</span>
                            <span className="text-muted">{facts(s)}</span>
                          </button>
                        </li>
                      ))}
                      <li className="text-xs text-muted">Changing the stay re-plans what you haven&apos;t locked around it.</li>
                    </ul>
                  )}
                </>
              ) : (
                <p className="text-sm text-muted">No stay was found yet. Choose one before you go.</p>
              )}
            </div>
          )}

          <div className="space-y-2 rounded-2xl border border-border bg-surface p-3">
            <p className="text-xs font-semibold tracking-wide text-accent uppercase">Cost breakdown · whole group</p>
            <ul aria-label="Costs" className="space-y-2 text-sm">
              {itinerary.costs.map((c) => (
                <li key={c.component}>
                  <p className="flex items-baseline justify-between gap-2">
                    <span className="font-medium">{c.label}</span>
                    <span className={c.low == null ? "text-muted" : "font-medium"}>
                      {costText(c, itinerary.currency)}
                      {c.status === "estimate" && <span className="ml-1 font-normal text-muted">(estimate)</span>}
                    </span>
                  </p>
                  <p className="text-xs text-muted">{c.basis}</p>
                </li>
              ))}
            </ul>
            <div className="border-t border-border pt-2 text-sm">
              {known ? (
                <p>
                  <span className="font-medium">Known so far: {costText(known, itinerary.currency)}</span>
                  {missing.length > 0 && <span className="text-muted"> · not included: {missing.join(", ")}</span>}
                </p>
              ) : (
                <p className="text-muted">Nothing here is priced yet.</p>
              )}
              <p className={overBudget || mayBeOver ? "text-warn" : "text-muted"}>
                {overBudget
                  ? `That is already above your ${formatMoney(prefs.budget, itinerary.currency)} budget.`
                  : mayBeOver
                    ? `The upper end is already above your ${formatMoney(prefs.budget, itinerary.currency)} budget, with more still to add.`
                    : `Your budget is ${formatMoney(prefs.budget, itinerary.currency)}. This isn't a total, so it can't say whether the trip fits.`}
              </p>
            </div>
          </div>

          <div className="rounded-2xl border border-border bg-surface p-3 text-sm">
            <button type="button" aria-expanded={details} onClick={() => setDetails(!details)} className="flex h-11 w-full items-center justify-between font-medium">
              How this was planned <span aria-hidden>{details ? "−" : "+"}</span>
            </button>
            {details && (
              <ul className="list-disc space-y-1 pl-5 text-muted">
                {itinerary.assumptions.map((a) => (
                  <li key={a}>{a}</li>
                ))}
              </ul>
            )}
          </div>
        </aside>
      </div>
    </section>
  );
}

function Line({
  item,
  unit,
  locked,
  open,
  busy,
  onToggle,
  onLock,
  onReplace,
}: {
  item: ItineraryItem;
  unit: string;
  locked: boolean;
  open: boolean;
  busy: boolean;
  onToggle: () => void;
  onLock: () => void;
  onReplace: (placeId: string) => void;
}) {
  const place = item.place;
  const swappable = item.kind === "meal" || item.kind === "activity";
  const times = item.start ? `${clock(item.start)}${item.end ? ` to ${clock(item.end)}` : ""}` : "Time not known";
  return (
    <li className="border-t border-border py-3 first:border-t-0 first:pt-0 last:pb-0" data-slot={item.slot}>
      {item.leg && <p className="mb-1.5 pl-9 text-xs text-muted">↓ {legText(item.leg, unit)}</p>}
      <div className="flex gap-3">
        <span aria-hidden className="mt-0.5 w-6 shrink-0 text-center text-lg">
          {kindIcon[item.kind] ?? "•"}
        </span>
        <div className="min-w-0 flex-1 space-y-1">
          <p className="text-sm text-muted">
            <span className="font-medium text-fg">{times}</span> · {item.title}
          </p>
          {place ? (
            <>
              <p className="font-medium">
                <a href={place.mapsUrl} target="_blank" rel="noreferrer" className="inline-flex min-h-6 items-center underline decoration-border underline-offset-2 hover:text-accent">
                  {place.name} <ExternalIcon />
                </a>
                {locked && (
                  <span className="ml-2 rounded-full bg-accent/12 px-2 py-0.5 text-xs font-medium text-accent">Locked</span>
                )}
              </p>
              <p className="text-sm text-muted">{facts(place)}</p>
              {item.hours && (
                <p className={`text-sm ${item.hours === "open" ? "text-emerald-700 dark:text-emerald-400" : "text-warn"}`}>
                  {item.hours === "open" ? "Open then" : item.hours === "closed" ? "May be closed then" : "Hours not published"}
                  {place.hoursLine && <span className="text-muted"> · {place.hoursLine}</span>}
                </p>
              )}
            </>
          ) : (
            swappable && <p className="text-sm text-muted">{item.note}</p>
          )}
          {item.note && (place || !swappable) && <p className="text-sm text-muted">{item.note}</p>}
          {swappable && place && (
            <div className="flex flex-wrap gap-2 pt-1">
              {item.alternatives.length > 0 && (
                <button type="button" aria-expanded={open} onClick={onToggle} className={button}>
                  Replace
                </button>
              )}
              <button type="button" aria-pressed={locked} onClick={onLock} className={button}>
                {locked ? "Unlock" : "Lock"}
              </button>
            </div>
          )}
          {swappable && !place && item.alternatives.length > 0 && (
            <button type="button" aria-expanded={open} onClick={onToggle} className={button}>
              Choose a place
            </button>
          )}
          {open && (
            <ul aria-label={`Other places for ${item.title.toLowerCase()}`} className="space-y-1.5 pt-1">
              {item.alternatives.map((a) => (
                <li key={a.placeId}>
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => onReplace(a.placeId)}
                    className="flex min-h-11 w-full flex-col items-start rounded-lg border border-border px-3 py-1.5 text-left text-sm hover:border-accent"
                  >
                    <span className="font-medium">{a.name}</span>
                    <span className="text-muted">{facts(a)}</span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
      </div>
    </li>
  );
}
