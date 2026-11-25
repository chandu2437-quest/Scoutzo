"use client";

import Image from "next/image";
import { useCallback, useEffect, useRef, useState, useTransition } from "react";
import {
  panelIdeas,
  panelMovies,
  type PanelOption,
} from "@/app/actions/plan-panel";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import {
  addToPlan,
  clearStepPlace,
  mergeIntoStep,
  repairStepPlace,
} from "@/app/actions/plans";
import { cached } from "./idea-places";
import { StopPlaceDetails, type StopPlace } from "./plan-stop";
import { isTmdbPath, tmdbSrc } from "./poster";

type Category = "restaurants" | "activities";
type Found = BrowsePlacesResponse["places"][number];

const food =
  /\b(food|eat|restaurants?|cafe|café|coffee|tea|bakery|biryani|pizza|burger|dosa|brunch|breakfast|lunch|dinner|snack|dessert|ice cream|bar|pub|drinks?|buffet|street food)\b/i;

/** Food words → restaurants; anything else → activities. */
export function guessCategory(text: string): Category {
  return food.test(text) ? "restaurants" : "activities";
}

/** The position only when the browser already allows it (never prompts). */
async function allowedPosition(): Promise<{
  latitude: number;
  longitude: number;
} | null> {
  if (!("geolocation" in navigator)) return null;
  const state = await navigator.permissions
    ?.query({ name: "geolocation" })
    .then((s) => s.state)
    .catch(() => "prompt");
  if (state !== "granted") return null;
  return new Promise((resolve) =>
    navigator.geolocation.getCurrentPosition(
      (p) =>
        resolve({
          latitude: Math.round(p.coords.latitude * 1000) / 1000,
          longitude: Math.round(p.coords.longitude * 1000) / 1000,
        }),
      () => resolve(null),
      { maximumAge: 10 * 60 * 1000, timeout: 10_000 },
    ),
  );
}

/**
 * Search real places (restaurants or things to do) near the viewer or in the event's area, and pick one. One provider
 * search per query, cached in this tab like the rest of the app.
 */
export function PlacePicker({
  initialQuery,
  initialCategory,
  area,
  actionLabel,
  onPick,
}: {
  initialQuery: string;
  initialCategory: Category;
  area: string | null;
  actionLabel: string;
  onPick: (place: {
    placeId: string;
    name: string;
    kind: "restaurant" | "activity";
    /** The provider's photo reference, for a thumbnail (shown via /place-photo, never stored). */
    photoName?: string | null;
  }) => Promise<string | null>;
}) {
  const [category, setCategory] = useState<Category>(initialCategory);
  const [input, setInput] = useState(initialQuery);
  const [query, setQuery] = useState(initialQuery);
  const [results, setResults] = useState<
    BrowsePlacesResponse | null | "loading"
  >("loading");
  const [error, setError] = useState<string | null>(null);
  const [pending, start] = useTransition();
  const [picked, setPicked] = useState<string | null>(null);
  // One search returns up to 20 places; show 10, then the rest of the same results (no new, billed search).
  const [shown, setShown] = useState(10);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      setResults("loading");
      setShown(10);
      const position = await allowedPosition();
      const q = query.trim() || null;
      const key = JSON.stringify(["plan-places", category, q, area, position]);
      const result = await cached(key, () =>
        browsePlaces({
          category,
          kind: null,
          query: q,
          area: area || null,
          latitude: position?.latitude ?? null,
          longitude: position?.longitude ?? null,
        }),
      );
      if (!cancelled) setResults(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [category, query, area]);

  const tab = (c: Category, label: string) => (
    <button
      type="button"
      onClick={() => setCategory(c)}
      aria-pressed={category === c}
      className={`h-8 rounded-full px-3 text-[13px] ${category === c ? "bg-accent font-semibold text-accent-fg" : "bg-surface hover:text-accent"}`}
    >
      {label}
    </button>
  );

  return (
    <div className="space-y-2">
      <div className="flex flex-wrap items-center gap-2">
        {tab("restaurants", "Food")}
        {tab("activities", "Things to do")}
        <form
          onSubmit={(e) => {
            e.preventDefault();
            setQuery(input);
          }}
          className="flex min-w-48 flex-1 gap-1.5"
        >
          <input
            value={input}
            onChange={(e) => setInput(e.target.value)}
            maxLength={60}
            placeholder={
              category === "restaurants"
                ? "Cuisine, dish or name"
                : "Activity or place"
            }
            aria-label="Search places"
            className="h-8 min-w-0 flex-1 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
          />
          <button
            type="submit"
            className="h-8 rounded-lg border border-border px-3 text-sm hover:border-accent"
          >
            Search
          </button>
        </form>
      </div>
      {results === "loading" ? (
        <p className="py-3 text-sm text-muted">
          Finding places{area ? ` in ${area}` : " near you"}…
        </p>
      ) : !results || results.places.length === 0 ? (
        <p className="py-3 text-sm text-muted">
          {results?.note ?? "Places couldn't be loaded right now."}
        </p>
      ) : (
        <ul className="max-h-80 divide-y divide-border overflow-y-auto rounded-lg border border-border">
          {results.places.slice(0, shown).map((p: Found) => (
            <li
              key={p.place.externalId}
              className="flex items-center gap-3 p-2"
            >
              <span className="relative size-11 shrink-0 overflow-hidden rounded-md bg-surface-2">
                {p.place.photo && (
                  <Image
                    src={`/place-photo?name=${encodeURIComponent(p.place.photo.name)}`}
                    alt=""
                    fill
                    sizes="44px"
                    className="object-cover"
                  />
                )}
              </span>
              <span className="min-w-0 flex-1">
                <span className="block truncate text-sm font-medium">
                  {p.place.name}
                </span>
                <span className="block truncate text-xs text-muted">
                  {[
                    p.place.rating !== null
                      ? `★ ${p.place.rating.toFixed(1)}`
                      : null,
                    p.distanceMeters !== null
                      ? p.distanceMeters < 1000
                        ? `${p.distanceMeters} m`
                        : `${(p.distanceMeters / 1000).toFixed(1)} km`
                      : null,
                    p.place.category,
                  ]
                    .filter(Boolean)
                    .join(" · ")}
                </span>
              </span>
              <button
                type="button"
                disabled={pending}
                onClick={() =>
                  start(async () => {
                    setError(
                      await onPick({
                        placeId: p.place.externalId,
                        name: p.place.name,
                        kind:
                          category === "restaurants"
                            ? "restaurant"
                            : "activity",
                        photoName: p.place.photo?.name ?? null,
                      }),
                    );
                    setPicked(p.place.externalId);
                  })
                }
                className="h-8 shrink-0 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg disabled:opacity-60"
              >
                {picked === p.place.externalId && !error
                  ? "✓ Added"
                  : actionLabel}
              </button>
            </li>
          ))}
        </ul>
      )}
      {results && results !== "loading" && results.places.length > shown && (
        <button
          type="button"
          onClick={() => setShown(results.places.length)}
          className="h-9 w-full rounded-lg border border-border text-[13px] font-semibold hover:border-accent"
        >
          Show {results.places.length - shown} more
        </button>
      )}
      {results && results !== "loading" && results.provider && (
        <p className="text-[11px] text-muted">
          Results from {results.provider}
        </p>
      )}
      {error && <p className="text-sm text-danger">{error}</p>}
    </div>
  );
}

export type StepView = {
  id: string;
  itemType: string;
  title: string;
  placeName: string | null;
  placeUrl: string | null;
};

/**
 * A step's place: "📍 Kanchi Cafe · Directions ↗ · Change · Remove", or "📍 Add a place" that opens a search pre-filled
 * from the step's title. Your own steps without a place can instead become the place of another step.
 */
export function StepPlace({
  planId,
  step,
  place,
  others,
  area,
  country = null,
  viewerCountry = null,
  check = null,
}: {
  planId: string;
  step: StepView;
  place: StopPlace | null;
  /** What changed at the place since planning (closed, or not open at the step's time), from live provider facts. */
  check?: { kind: string; message: string } | null;
  others: StepView[];
  area: string | null;
  /** For the price symbol ($ / ₹). */
  country?: string | null;
  /** The viewer's country, for miles vs km. */
  viewerCountry?: string | null;
}) {
  const [open, setOpen] = useState(false);
  const [pending, start] = useTransition();
  const [error, setError] = useState<string | null>(null);
  // A step added from a restaurant's page names only the place (its title is the place name): offer to fold it into
  // another step as that step's place. Ordinary steps ("Brunch at the market") just get "Add a place".
  const merge =
    step.itemType === "custom" &&
    step.placeName !== null &&
    step.placeName === step.title
      ? others.filter((o) => !o.placeName)
      : [];

  return (
    <div className="space-y-2">
      {check && (
        <div role="note" className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-lg border border-warn-border bg-warn-bg px-3 py-2 text-sm text-warn">
          <span>
            <span aria-hidden>⚠️ </span>
            {check.message}
          </span>
          {!open && (
            <button type="button" onClick={() => setOpen(true)} className="font-semibold underline underline-offset-2">
              Find another place
            </button>
          )}
        </div>
      )}
      <div className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
        {step.placeName ? (
          <>
            {place ? (
              <StopPlaceDetails
                place={place}
                stepTitle={step.title}
                country={country}
                viewerCountry={viewerCountry}
              />
            ) : (
              <span className="inline-flex min-w-0 items-center gap-1 font-medium">
                <span aria-hidden>📍</span>
                <span className="truncate">{step.placeName}</span>
              </span>
            )}
            <button
              type="button"
              onClick={() => setOpen((o) => !o)}
              className="text-[13px] text-muted hover:text-accent"
            >
              {open ? "Close" : "Change"}
            </button>
            <button
              type="button"
              disabled={pending}
              onClick={() =>
                start(async () =>
                  setError(
                    (await clearStepPlace(planId, step.id)).error ?? null,
                  ),
                )
              }
              className="text-[13px] text-muted hover:text-danger"
            >
              Remove
            </button>
          </>
        ) : (
          <button
            type="button"
            onClick={() => setOpen((o) => !o)}
            className="text-[13px] font-semibold text-accent hover:underline"
          >
            {open ? "Close" : "📍 Add a place"}
          </button>
        )}
        {merge.length > 0 && (
          <label className="inline-flex items-center gap-1.5 text-[13px] text-muted">
            or use as the place for
            <select
              defaultValue=""
              disabled={pending}
              onChange={(e) => {
                const target = e.target.value;
                if (target)
                  start(async () =>
                    setError(
                      (await mergeIntoStep(planId, step.id, target)).error ??
                        null,
                    ),
                  );
              }}
              className="h-7 max-w-44 rounded-md border border-border bg-bg px-1.5 text-[13px]"
            >
              <option value="">a step…</option>
              {merge.map((o) => (
                <option key={o.id} value={o.id}>
                  {o.title}
                </option>
              ))}
            </select>
          </label>
        )}
      </div>
      {open && (
        <div className="rounded-xl border border-border bg-bg p-3">
          <PlacePicker
            initialQuery={step.title}
            initialCategory={guessCategory(step.title)}
            area={area}
            actionLabel="Use this"
            onPick={async (place) => {
              const result = await addToPlan(
                planId,
                {
                  type: "place",
                  name: place.name,
                  placeId: place.placeId,
                  kind: place.kind,
                },
                null,
                step.id,
              );
              if (result.ok) setOpen(false);
              return result.ok ? null : result.error;
            }}
          />
        </div>
      )}
      {error && <p className="text-sm text-danger">{error}</p>}
    </div>
  );
}

type Tab = "restaurants" | "activities" | "movies" | "ideas" | "own";

/**
 * "+ Add to itinerary": restaurants, activities, movies, ideas, or your own step, all from the event page. Places search
 * near the event's area; movies and ideas come from our catalog and editorial ideas.
 */
export function AddToItinerary({
  planId,
  occasion,
  area,
  children,
}: {
  planId: string;
  occasion: string | null;
  area: string | null;
  /** The "Your own" form. */
  children: React.ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const [tab, setTab] = useState<Tab>(
    occasion === "movie-night" ? "movies" : "restaurants",
  );
  const tabs: { key: Tab; label: string }[] = [
    { key: "restaurants", label: "Restaurants" },
    { key: "activities", label: "Activities" },
    { key: "movies", label: "Movies" },
    { key: "ideas", label: "Ideas" },
    { key: "own", label: "Your own" },
  ];

  if (!open) {
    return (
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="flex h-12 w-full items-center justify-center gap-2 rounded-xl border-2 border-dashed border-accent/50 text-sm font-semibold text-accent transition hover:border-accent hover:bg-accent/5"
      >
        + Add to itinerary
      </button>
    );
  }

  return (
    <section
      aria-label="Add to itinerary"
      className="space-y-3 rounded-2xl border border-accent/40 bg-surface p-4"
    >
      <div className="flex items-center justify-between gap-3">
        <h3 className="text-base font-semibold">Add to itinerary</h3>
        <button
          type="button"
          onClick={() => setOpen(false)}
          aria-label="Close"
          className="grid size-8 place-items-center rounded-full text-muted hover:bg-surface-2"
        >
          ×
        </button>
      </div>
      <div
        role="tablist"
        className="-mx-1 flex gap-1 overflow-x-auto px-1 [scrollbar-width:none]"
      >
        {tabs.map((t) => (
          <button
            key={t.key}
            type="button"
            role="tab"
            aria-selected={tab === t.key}
            onClick={() => setTab(t.key)}
            className={`h-9 shrink-0 rounded-full px-3.5 text-[13px] whitespace-nowrap ${tab === t.key ? "bg-accent font-semibold text-accent-fg" : "bg-bg ring-1 ring-border hover:text-accent"}`}
          >
            {t.label}
          </button>
        ))}
      </div>
      {(tab === "restaurants" || tab === "activities") && (
        <PlacePicker
          key={tab}
          initialQuery=""
          initialCategory={tab}
          area={area}
          actionLabel="+ Add"
          onPick={async (place) => {
            const result = await addToPlan(planId, {
              type: "place",
              name: place.name,
              placeId: place.placeId,
              kind: place.kind,
            });
            return result.ok ? null : result.error;
          }}
        />
      )}
      {tab === "movies" && <MoviesTab planId={planId} />}
      {tab === "ideas" && <IdeasTab planId={planId} occasion={occasion} />}
      {tab === "own" && children}
    </section>
  );
}

function OptionRows({
  planId,
  options,
}: {
  planId: string;
  options: PanelOption[];
}) {
  const [added, setAdded] = useState<Set<string>>(new Set());
  const [error, setError] = useState<string | null>(null);
  const [pending, start] = useTransition();
  return (
    <>
      <ul className="divide-y divide-border rounded-lg border border-border">
        {options.map((o) => (
          <li key={o.id} className="flex items-center gap-3 p-2">
            {!o.experience && (
              <span className="relative h-12 w-8 shrink-0 overflow-hidden rounded bg-surface-2">
                {isTmdbPath(o.posterPath) && (
                  <Image
                    src={tmdbSrc("poster", o.posterPath)}
                    alt=""
                    fill
                    sizes="32px"
                    className="object-cover"
                  />
                )}
              </span>
            )}
            <span className="min-w-0 flex-1">
              <span className="block truncate text-sm font-medium">
                {o.title}
              </span>
              {o.note && (
                <span className="block truncate text-xs text-muted">
                  {o.note}
                </span>
              )}
            </span>
            <button
              type="button"
              disabled={pending || added.has(o.id)}
              onClick={() =>
                start(async () => {
                  const result = await addToPlan(planId, {
                    type: o.experience ? "experience" : "title",
                    id: o.id,
                  });
                  if (result.ok) setAdded((s) => new Set(s).add(o.id));
                  else setError(result.error);
                })
              }
              className="h-8 shrink-0 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg disabled:opacity-60"
            >
              {added.has(o.id) ? "✓ Added" : "+ Add"}
            </button>
          </li>
        ))}
      </ul>
      {error && <p className="text-sm text-danger">{error}</p>}
    </>
  );
}

function MoviesTab({ planId }: { planId: string }) {
  const [input, setInput] = useState("");
  const [query, setQuery] = useState<string | null>(null);
  const [groups, setGroups] = useState<
    { heading: string; items: PanelOption[] }[] | null
  >(null);
  useEffect(() => {
    let cancelled = false;
    panelMovies(query).then((g) => !cancelled && setGroups(g));
    return () => {
      cancelled = true;
    };
  }, [query]);
  return (
    <div className="space-y-3">
      <form
        onSubmit={(e) => {
          e.preventDefault();
          setGroups(null);
          setQuery(input.trim() || null);
        }}
        className="flex gap-1.5"
      >
        <input
          value={input}
          onChange={(e) => setInput(e.target.value)}
          maxLength={80}
          placeholder="Search a movie or show"
          aria-label="Search a movie or show"
          className="h-8 min-w-0 flex-1 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
        />
        <button
          type="submit"
          className="h-8 rounded-lg border border-border px-3 text-sm hover:border-accent"
        >
          Search
        </button>
      </form>
      {groups === null ? (
        <p className="text-sm text-muted">Loading…</p>
      ) : groups.every((g) => g.items.length === 0) ? (
        <p className="text-sm text-muted">Nothing found.</p>
      ) : (
        groups.map((g) => (
          <div key={g.heading} className="space-y-1.5">
            <p className="text-xs font-semibold tracking-wide text-muted uppercase">
              {g.heading}
            </p>
            <OptionRows planId={planId} options={g.items} />
          </div>
        ))
      )}
    </div>
  );
}

function IdeasTab({
  planId,
  occasion,
}: {
  planId: string;
  occasion: string | null;
}) {
  const [ideas, setIdeas] = useState<PanelOption[] | null>(null);
  useEffect(() => {
    let cancelled = false;
    panelIdeas(occasion).then((i) => !cancelled && setIdeas(i));
    return () => {
      cancelled = true;
    };
  }, [occasion]);
  return ideas === null ? (
    <p className="text-sm text-muted">Loading…</p>
  ) : (
    <OptionRows planId={planId} options={ideas} />
  );
}

/**
 * For steps saved by older versions: the place lives in the notes as "address · https://maps.google.com/?cid=…" instead of
 * being attached. Fixes itself when the plan opens (one search, once): finds the place by the step's name and address,
 * attaches it with its kind and clears the link. If that fails, offers a button to try again.
 */
export function LegacyPlaceFix({
  planId,
  itemId,
  title,
  notes,
}: {
  planId: string;
  itemId: string;
  title: string;
  notes: string;
}) {
  const [pending, start] = useTransition();
  const [error, setError] = useState<string | null>(null);
  const tried = useRef(false);
  const label = title.includes(":") ? title.split(":")[0].trim() : "";
  const name = title.includes(":")
    ? title.slice(title.indexOf(":") + 1).trim()
    : title;
  const address =
    notes.split(" · ").find((part) => !part.startsWith("http")) ?? null;
  const kind =
    /dinner|lunch|brunch|breakfast|food|dessert|coffee|snack|drinks|restaurant|cafe|kitchen|grill|bistro|biryani|pizza|bar\b/i.test(
      `${label} ${name}`,
    )
      ? "restaurant"
      : "activity";
  const fix = useCallback(
    () =>
      start(async () =>
        setError(
          (await repairStepPlace(planId, itemId, name, address, kind)).error ??
            null,
        ),
      ),
    [planId, itemId, name, address, kind],
  );
  useEffect(() => {
    if (tried.current) return;
    tried.current = true;
    fix();
  }, [fix]);

  return (
    <p className="flex flex-wrap items-center gap-2 text-[13px]">
      {pending ? (
        <span className="text-muted">📍 Finding {name} on the map…</span>
      ) : error ? (
        <>
          <span className="text-muted">
            Couldn&apos;t find this place on the map.
          </span>
          <button
            type="button"
            onClick={fix}
            className="h-7 rounded-full bg-accent px-3 text-xs font-semibold text-accent-fg"
          >
            Try again
          </button>
        </>
      ) : null}
    </p>
  );
}
