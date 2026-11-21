"use client";

import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useEffect, useRef, useState, useTransition } from "react";
import { plansForPicker } from "@/app/actions/plans";
import {
  findCombination,
  findPlaces,
  getNowShowing,
  getPlaceExtras,
  saveCombinationAsPlan,
  type CombinationResponse,
  type NearbyPlacesResponse,
  type NowShowing,
  type PlaceExtras,
} from "@/app/actions/places";
import { AddToPlan } from "./add-to-plan";
import { CrosshairIcon, MapPinIcon, SearchIcon } from "./icons";

export type Place = NearbyPlacesResponse["places"][number];
type PlanOption = {
  id: string;
  title: string;
  status: string;
  startDate: string | null;
  endDate: string | null;
};
type Position = { latitude: number; longitude: number };
type Filters = {
  openNow: boolean;
  minRating: number | null;
  maxPriceLevel: number | null;
  maxDistanceMeters: number | null;
};

const noFilters: Filters = {
  openNow: false,
  minRating: null,
  maxPriceLevel: null,
  maxDistanceMeters: null,
};

const chip = (on: boolean) =>
  `h-8 rounded-full border px-3 text-xs transition ${on ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent hover:text-accent"}`;

/**
 * Browser-memory cache for this visit: going back to an area or position you already searched costs no new provider
 * calls. Nothing is stored on our servers (the provider's terms don't allow keeping its content).
 */
const cache = new Map<string, { at: number; value: Promise<unknown> }>();
const cacheMs = 10 * 60 * 1000;
export function cached<T>(key: string, load: () => Promise<T>): Promise<T> {
  const hit = cache.get(key);
  if (hit && Date.now() - hit.at < cacheMs) return hit.value as Promise<T>;
  const value = load().then((r) => {
    if (r === null) cache.delete(key); // don't keep failures
    return r;
  });
  cache.set(key, { at: Date.now(), value });
  return value;
}

/**
 * Places for an idea, straight away: near the viewer (if they share their position) or in an area they type.
 * Filters run on the loaded results (no extra provider calls). Multi-step ideas (dinner + a movie) also get compact,
 * ready-made combinations with a suggested timeline. Everything shown comes from the places provider.
 */
export function IdeaPlaces({
  experienceId,
  ideaTitle,
  occasion,
  country,
  city,
  searchLabel,
  steps,
  signedIn,
  cuisines = [],
  favouriteCuisines = [],
}: {
  experienceId: string;
  ideaTitle: string;
  occasion: string | null;
  country: string;
  city: string | null;
  searchLabel: string;
  steps: { label: string; placeSearch: string; minutes: number }[];
  signedIn: boolean;
  /** Offered only for restaurant ideas; empty otherwise. */
  cuisines?: { code: string; name: string }[];
  /** The viewer's saved cuisines (from Preferences), shown first. */
  favouriteCuisines?: string[];
}) {
  const [position, setPosition] = useState<Position | null>(null);
  const [locating, setLocating] = useState(false);
  const [ready, setReady] = useState(false);
  const [areaInput, setAreaInput] = useState("");
  const [area, setArea] = useState<string | null>(null);
  const [filters, setFilters] = useState<Filters>(noFilters);
  // One cuisine at a time narrows the restaurant search (a new provider search, cached like any other).
  const [cuisine, setCuisine] = useState<string | null>(null);
  const cuisineName = cuisines.find((c) => c.code === cuisine)?.name ?? null;

  const locate = useCallback(() => {
    if (!navigator.geolocation) return;
    setLocating(true);
    navigator.geolocation.getCurrentPosition(
      (p) => {
        setLocating(false);
        // ~100 m is enough, and the same rounding the API applies; it also lets the cache recognise a repeat search.
        setPosition({
          latitude: Math.round(p.coords.latitude * 1000) / 1000,
          longitude: Math.round(p.coords.longitude * 1000) / 1000,
        });
        setArea(null);
        setAreaInput("");
      },
      () => setLocating(false),
      { maximumAge: 10 * 60 * 1000, timeout: 15_000 },
    );
  }, []);

  useEffect(() => {
    let cancelled = false;
    (async () => {
      // Use the position straight away only if the viewer already allowed it; never prompt on page load.
      const state = await navigator.permissions
        ?.query({ name: "geolocation" })
        .then((s) => s.state)
        .catch(() => "prompt");
      if (cancelled) return;
      if (state === "granted") locate();
      setReady(true);
    })();
    return () => {
      cancelled = true;
    };
  }, [locate]);

  const nearMe = position !== null && area === null;
  const where = area ?? (nearMe ? "near you" : city ? `in ${city}` : null);
  const set = (patch: Partial<Filters>) =>
    setFilters((f) => ({ ...f, ...patch }));

  return (
    <div className="space-y-6">
      {/* One slim toolbar: where to look, and filters. */}
      <section
        aria-label="Where and filters"
        className="sticky top-14 z-10 -mx-4 space-y-2 border-b border-border bg-bg/90 px-4 py-2 backdrop-blur sm:-mx-6 sm:px-6"
      >
        <div className="flex flex-wrap items-center gap-2">
          <form
            className="flex min-w-56 flex-1 items-center gap-1.5"
            onSubmit={(e) => {
              e.preventDefault();
              setArea(areaInput.trim() || null);
            }}
          >
            <label className="flex h-9 flex-1 items-center gap-2 rounded-lg border border-border bg-surface px-3 focus-within:border-accent">
              <SearchIcon className="size-4 text-muted" />
              <input
                value={areaInput}
                onChange={(e) => setAreaInput(e.target.value)}
                placeholder={`Search an area, e.g. ${country === "IN" ? "Gachibowli" : "Downtown"}`}
                maxLength={100}
                aria-label="Area to search in"
                className="w-full bg-transparent text-sm outline-none"
              />
            </label>
            <button
              type="submit"
              className="h-9 rounded-lg bg-accent px-3 text-sm font-semibold text-accent-fg hover:opacity-90"
            >
              Go
            </button>
          </form>
          <button
            type="button"
            onClick={locate}
            disabled={locating}
            className={`inline-flex h-9 items-center gap-1.5 rounded-lg border px-3 text-sm disabled:opacity-60 ${nearMe ? "border-accent text-accent" : "border-border hover:border-accent"}`}
          >
            <CrosshairIcon className="size-4" />
            {locating ? "Locating…" : "Near me"}
          </button>
        </div>
        <div
          className="flex flex-wrap items-center gap-1.5"
          aria-label="Filters"
        >
          <span className="mr-1 text-xs text-muted">
            {area ? (
              <>
                In <span className="font-medium text-fg">{area}</span> ·{" "}
                <button
                  type="button"
                  onClick={() => {
                    setArea(null);
                    setAreaInput("");
                  }}
                  className="text-accent hover:underline"
                >
                  clear
                </button>
              </>
            ) : nearMe ? (
              "Near you (location not stored)"
            ) : city ? (
              `In ${city}`
            ) : (
              "Pick an area or use Near me"
            )}
          </span>
          <button
            type="button"
            aria-pressed={filters.openNow}
            onClick={() => set({ openNow: !filters.openNow })}
            className={chip(filters.openNow)}
          >
            Open now
          </button>
          <button
            type="button"
            aria-pressed={filters.minRating === 4}
            onClick={() =>
              set({ minRating: filters.minRating === 4 ? null : 4 })
            }
            className={chip(filters.minRating === 4)}
          >
            ★ 4+
          </button>
          {[
            { level: 1, name: "Inexpensive" },
            { level: 2, name: "≤ Moderate" },
          ].map((p) => (
            <button
              key={p.level}
              type="button"
              aria-pressed={filters.maxPriceLevel === p.level}
              onClick={() =>
                set({
                  maxPriceLevel:
                    filters.maxPriceLevel === p.level ? null : p.level,
                })
              }
              className={chip(filters.maxPriceLevel === p.level)}
            >
              {p.name}
            </button>
          ))}
          {position &&
            [1000, 3000].map((m) => (
              <button
                key={m}
                type="button"
                aria-pressed={filters.maxDistanceMeters === m}
                onClick={() =>
                  set({
                    maxDistanceMeters:
                      filters.maxDistanceMeters === m ? null : m,
                  })
                }
                className={chip(filters.maxDistanceMeters === m)}
              >
                ≤ {distanceLabel(m, country)}
              </button>
            ))}
        </div>
        {cuisines.length > 0 && (
          <CuisinePicker
            cuisines={cuisines}
            favourites={favouriteCuisines}
            value={cuisine}
            onChange={setCuisine}
            signedIn={signedIn}
          />
        )}
      </section>

      {ready && steps.length >= 2 && (
        <Combinations
          experienceId={experienceId}
          ideaTitle={ideaTitle}
          occasion={occasion}
          country={country}
          city={city}
          area={area}
          position={position}
          steps={steps}
          signedIn={signedIn}
          cuisine={cuisine}
        />
      )}

      {ready && (
        <PlacesList
          experienceId={experienceId}
          country={country}
          city={city}
          area={area}
          position={position}
          filters={filters}
          cuisine={cuisine}
          heading={`${cuisineName ? `${cuisineName} · ` : ""}${capitalise(steps.length >= 2 ? searchLabel : "places")} ${where ?? ""}`.trim()}
        />
      )}
    </div>
  );
}

/**
 * "Any" plus the viewer's favourite cuisines as chips, and every other cuisine in a menu. Picking one searches
 * restaurants of that cuisine (one provider search per cuisine, then cached in this tab).
 */
function CuisinePicker({
  cuisines,
  favourites,
  value,
  onChange,
  signedIn,
}: {
  cuisines: { code: string; name: string }[];
  favourites: string[];
  value: string | null;
  onChange: (code: string | null) => void;
  signedIn: boolean;
}) {
  const favouriteChoices = favourites
    .map((code) => cuisines.find((c) => c.code === code))
    .filter((c): c is { code: string; name: string } => !!c);
  const chips = [
    ...favouriteChoices,
    // A cuisine picked from the menu shows as a chip too, so it's clear what's applied.
    ...(value && !favourites.includes(value)
      ? cuisines.filter((c) => c.code === value)
      : []),
  ];
  const others = cuisines.filter((c) => !favourites.includes(c.code));

  return (
    <div className="flex flex-wrap items-center gap-1.5" aria-label="Cuisine">
      <span className="mr-1 text-xs text-muted">
        {favouriteChoices.length > 0 ? "Your cuisines:" : "Cuisine:"}
      </span>
      <button
        type="button"
        aria-pressed={value === null}
        onClick={() => onChange(null)}
        className={chip(value === null)}
      >
        Any
      </button>
      {chips.map((c) => (
        <button
          key={c.code}
          type="button"
          aria-pressed={value === c.code}
          onClick={() => onChange(value === c.code ? null : c.code)}
          className={chip(value === c.code)}
        >
          {c.name}
        </button>
      ))}
      <select
        aria-label={favouriteChoices.length > 0 ? "Other cuisines" : "Choose a cuisine"}
        value=""
        onChange={(e) => onChange(e.target.value || null)}
        className="h-8 rounded-full border border-border bg-surface px-3 text-xs hover:border-accent"
      >
        <option value="">
          {favouriteChoices.length > 0 ? "Other cuisines…" : "Choose a cuisine…"}
        </option>
        {others.map((c) => (
          <option key={c.code} value={c.code}>
            {c.name}
          </option>
        ))}
      </select>
      {favouriteChoices.length === 0 && (
        <Link
          href={signedIn ? "/preferences" : "/login?next=/preferences"}
          className="text-xs text-muted underline hover:text-accent"
        >
          Save your favourites
        </Link>
      )}
    </div>
  );
}

function PlacesList({
  experienceId,
  country,
  city,
  area,
  position,
  filters,
  heading,
  cuisine,
}: {
  experienceId: string;
  country: string;
  city: string | null;
  area: string | null;
  position: Position | null;
  filters: Filters;
  heading: string;
  cuisine: string | null;
}) {
  // Results remember which request they answer; while they don't match the current one, we're loading.
  const requestKey = JSON.stringify([
    "places",
    experienceId,
    country,
    city,
    area,
    position,
    cuisine,
  ]);
  const [answer, setAnswer] = useState<{
    key: string;
    result: NearbyPlacesResponse | null;
  } | null>(null);

  useEffect(() => {
    let cancelled = false;
    cached(requestKey, () =>
      findPlaces({
        experienceId,
        country,
        city,
        area,
        latitude: position?.latitude ?? null,
        longitude: position?.longitude ?? null,
        cuisine,
      }),
    ).then((r) => {
      if (!cancelled) setAnswer({ key: requestKey, result: r });
    });
    return () => {
      cancelled = true;
    };
  }, [requestKey, experienceId, country, city, area, position, cuisine]);

  const loading = answer?.key !== requestKey;
  const result = loading ? null : answer!.result;

  if (!loading && result && !result.available && !result.provider) {
    return result.note ? (
      <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
        {result.note}
      </p>
    ) : null;
  }

  // Filters apply to what's loaded: an unknown value never passes a filter on it.
  const shown = (result?.places ?? []).filter(
    (p) =>
      (!filters.openNow || p.place.availabilityStatus === "open") &&
      (filters.minRating === null ||
        (p.place.rating ?? 0) >= filters.minRating) &&
      (filters.maxPriceLevel === null ||
        (p.place.priceLevel !== null &&
          p.place.priceLevel <= filters.maxPriceLevel)) &&
      (filters.maxDistanceMeters === null ||
        (p.distanceMeters !== null &&
          p.distanceMeters <= filters.maxDistanceMeters)),
  );

  return (
    <section aria-labelledby="places" className="space-y-3">
      <div className="flex items-baseline justify-between gap-3">
        <h2 id="places" className="text-base font-semibold tracking-tight">
          {heading}
        </h2>
        {result?.provider && (
          <p className="text-xs text-muted">
            {shown.length} of {result.places.length} · Results from{" "}
            {result.provider}
          </p>
        )}
      </div>

      {loading ? (
        <ul
          className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5"
          aria-label="Loading places"
        >
          {Array.from({ length: 10 }, (_, i) => (
            <li key={i} className="h-60 animate-pulse rounded-xl bg-surface" />
          ))}
        </ul>
      ) : result === null ? (
        <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
          Places couldn&apos;t be loaded right now.
        </p>
      ) : (
        <>
          {shown.length > 0 ? (
            <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5">
              {shown.map((p) => (
                <li key={p.place.externalId}>
                  <PlaceCard item={p} country={country} />
                </li>
              ))}
            </ul>
          ) : (
            result.places.length > 0 && (
              <p className="text-sm text-muted">
                No places match those filters.
              </p>
            )
          )}
          {result.note && <p className="text-sm text-muted">{result.note}</p>}
          <p className="text-xs text-muted">
            Details are as reported by {result.provider ?? "the provider"};
            check with the place before you go. Offers and weekday specials
            aren&apos;t supplied, so they aren&apos;t shown.
          </p>
        </>
      )}
    </section>
  );
}

/** A compact place card: the key facts at a glance; reviews, description, features and weekly hours under "More". */
/** One place: a compact tile; tapping it opens the details dialog (reviews and features load on demand). */
export function PlaceCard({ item, country }: { item: Place; country: string }) {
  const p = item.place;
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [extras, setExtras] = useState<PlaceExtras | null | "loading" | "idle">(
    "idle",
  );
  const [plans, setPlans] = useState<PlanOption[] | null | "loading">(
    "loading",
  );
  const [returnTo, setReturnTo] = useState("/");
  const today = todaysHours(p.weekdayHours);
  const status =
    p.availabilityStatus === "open"
      ? "Open"
      : p.availabilityStatus === "closed"
        ? "Closed"
        : null;

  /** Opens the details dialog; the costlier details are fetched the first time only. */
  const openDetails = () => {
    if (!dialogRef.current || dialogRef.current.open) return;
    dialogRef.current.showModal();
    setReturnTo(window.location.pathname);
    // The viewer's plans for "Add to plan" (our own API, not the provider); null when signed out.
    plansForPicker()
      .then((list) =>
        setPlans(
          list?.map((x) => ({
            id: x.id,
            title: x.title,
            status: x.status,
            startDate: x.startDate,
            endDate: x.endDate,
          })) ?? null,
        ),
      )
      .catch(() => setPlans(null));
    if (extras === "idle") {
      setExtras("loading");
      cached(`extras:${p.externalId}`, () => getPlaceExtras(p.externalId)).then(
        (e) => setExtras(e),
      );
    }
  };

  // The whole tile opens the details; links inside it (Maps, Website) keep their own behaviour.
  const onTileClick = (e: React.MouseEvent) => {
    if ((e.target as HTMLElement).closest("a")) return;
    openDetails();
  };

  return (
    <>
      <article
        role="button"
        tabIndex={0}
        aria-haspopup="dialog"
        aria-label={`${p.name}: details`}
        onClick={onTileClick}
        onKeyDown={(e) => {
          if (e.target !== e.currentTarget) return;
          if (e.key === "Enter" || e.key === " ") {
            e.preventDefault();
            openDetails();
          }
        }}
        className="group flex h-full cursor-pointer flex-col overflow-hidden rounded-xl border border-border bg-surface transition hover:-translate-y-0.5 hover:border-accent hover:shadow-lg focus-visible:border-accent focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-accent motion-reduce:transition-none motion-reduce:hover:translate-y-0"
      >
        <div className="relative aspect-[4/3] bg-surface-2">
          {p.photo && (
            <Image
              src={`/place-photo?name=${encodeURIComponent(p.photo.name)}`}
              alt=""
              fill
              sizes="(min-width: 1280px) 240px, (min-width: 1024px) 25vw, (min-width: 640px) 33vw, 50vw"
              className="object-cover"
              title={
                p.photo.authorName ? `Photo: ${p.photo.authorName}` : undefined
              }
            />
          )}
          {item.distanceMeters !== null && (
            <span className="absolute left-1.5 top-1.5 rounded-full bg-bg/85 px-2 py-0.5 text-[11px] font-medium backdrop-blur">
              {distanceLabel(item.distanceMeters, country)}
            </span>
          )}
        </div>
        <div className="flex flex-1 flex-col gap-0.5 p-2.5 text-xs">
          <h3
            className="line-clamp-2 text-sm font-semibold leading-snug group-hover:text-accent"
            title={p.name}
          >
            {p.name}
          </h3>
          <p className="truncate text-muted">
            {[p.category, priceLabel(p.priceLevel)].filter(Boolean).join(" · ")}
          </p>
          <p className="flex flex-wrap items-center gap-x-1.5">
            {p.rating !== null && (
              <span>
                <span aria-hidden className="text-accent">
                  ★
                </span>{" "}
                <span className="font-medium">{p.rating.toFixed(1)}</span>
                {p.ratingCount !== null && (
                  <span className="text-muted">
                    {" "}
                    ({compact(p.ratingCount)})
                  </span>
                )}
              </span>
            )}
            {status && (
              <span
                className={
                  status === "Open"
                    ? "text-emerald-600 dark:text-emerald-400"
                    : "text-muted"
                }
              >
                {status}
              </span>
            )}
          </p>
          {today && <p className="truncate text-muted">Today {today}</p>}
          {p.address && (
            <p className="flex items-center gap-1 text-muted" title={p.address}>
              <MapPinIcon className="size-3 shrink-0" />
              <span className="truncate">{p.address}</span>
            </p>
          )}
          <p className="mt-auto flex flex-wrap items-center gap-2.5 pt-1.5">
            <a
              href={p.sourceUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="font-medium text-accent hover:underline"
            >
              Maps
            </a>
            {p.websiteUrl && (
              <a
                href={p.websiteUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="text-muted hover:text-accent"
              >
                Website
              </a>
            )}
          </p>
        </div>
      </article>
      {/* Outside the tile, so clicks inside the dialog don't reach the tile's handler. */}
      <PlaceDialog
        dialogRef={dialogRef}
        item={item}
        country={country}
        extras={extras}
        today={today}
        status={status}
        plans={plans}
        returnTo={returnTo}
      />
    </>
  );
}

/**
 * A place's details in a modal dialog: what the card can't show (price per person, when it opens or closes, what it
 * serves, vibe, parking, payments, accessibility, reviews, the week's hours, phone, travel estimate) and actions
 * (add to plan, call, directions, website). Native <dialog>: focus stays inside; Escape and the backdrop close it,
 * with a short animation (none with reduced motion), and the page behind doesn't scroll. Everything is the
 * provider's, credited; AI summaries carry the provider's own disclosure.
 */
function PlaceDialog({
  dialogRef,
  item,
  country,
  extras,
  today,
  status,
  plans,
  returnTo,
}: {
  dialogRef: React.RefObject<HTMLDialogElement | null>;
  item: Place;
  country: string;
  extras: PlaceExtras | null | "loading" | "idle";
  today: string | null;
  status: string | null;
  plans: PlanOption[] | null | "loading";
  returnTo: string;
}) {
  const p = item.place;

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;
    // Lock the page behind while open; restore on close (however it was closed).
    const lock = new MutationObserver(() => {
      document.documentElement.style.overflow = dialog.open ? "hidden" : "";
    });
    lock.observe(dialog, { attributes: true, attributeFilter: ["open"] });
    // Escape: play the closing animation instead of vanishing.
    const onCancel = (e: Event) => {
      e.preventDefault();
      animateClose(dialog);
    };
    dialog.addEventListener("cancel", onCancel);
    return () => {
      lock.disconnect();
      dialog.removeEventListener("cancel", onCancel);
      document.documentElement.style.overflow = "";
    };
  }, [dialogRef]);

  const close = () => dialogRef.current && animateClose(dialogRef.current);
  const x = extras && typeof extras === "object" ? extras : null;
  const travel =
    item.distanceMeters !== null
      ? travelEstimate(item.distanceMeters, country)
      : null;
  const price = x?.priceRange
    ? priceRangeLabel(x.priceRange)
    : priceLabel(p.priceLevel);
  const openLine = x?.nextClosesAt
    ? `Open · closes ${formatClock(x.nextClosesAt)}`
    : x?.nextOpensAt
      ? `Closed · opens ${formatClock(x.nextOpensAt)}`
      : status
        ? `${status} now${today ? ` · ${today}` : ""}`
        : today;
  const todayIndex = (new Date().getDay() + 6) % 7;

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={`place-${p.externalId}`}
      onClick={(e) => {
        if (e.target === e.currentTarget) close(); // a click on the backdrop
      }}
      className="place-dialog m-auto max-h-[85vh] w-[min(32rem,calc(100vw-2rem))] overflow-hidden rounded-2xl border border-border bg-surface p-0 text-fg shadow-2xl backdrop:bg-black/50"
    >
      <div className="flex max-h-[85vh] flex-col">
        <div className="flex items-start gap-3 p-4 pb-3">
          <div className="relative size-14 shrink-0 overflow-hidden rounded-xl bg-surface-2">
            {p.photo && (
              <Image
                src={`/place-photo?name=${encodeURIComponent(p.photo.name)}`}
                alt=""
                fill
                sizes="56px"
                className="object-cover"
              />
            )}
          </div>
          <div className="min-w-0 flex-1">
            <h2
              id={`place-${p.externalId}`}
              className="font-semibold leading-snug"
            >
              {p.name}
            </h2>
            <p className="text-xs text-muted">
              {[p.category, price].filter(Boolean).join(" · ")}
            </p>
            {openLine && (
              <p
                className={`text-xs ${openLine.startsWith("Open") ? "text-emerald-600 dark:text-emerald-400" : "text-muted"}`}
              >
                {openLine}
              </p>
            )}
          </div>
          <button
            type="button"
            onClick={close}
            aria-label="Close"
            className="-mr-1 -mt-1 grid size-8 shrink-0 place-items-center rounded-full text-muted hover:bg-surface-2 hover:text-fg"
          >
            ✕
          </button>
        </div>

        {/* overscroll-contain: scrolling to the end here never scrolls the page. */}
        <div className="space-y-4 overflow-y-auto overscroll-contain border-t border-border px-4 py-3 text-sm">
          {extras === "loading" && (
            <div className="space-y-2" aria-label="Loading details">
              {[90, 70, 80, 60].map((w) => (
                <div
                  key={w}
                  className="h-3 animate-pulse rounded bg-surface-2"
                  style={{ width: `${w}%` }}
                />
              ))}
            </div>
          )}
          {extras === null && (
            <p className="text-xs text-muted">
              More details couldn&apos;t be loaded right now.
            </p>
          )}

          {x && (x.overview || x.summary) && (
            <Section title="About">
              <p className="text-muted">{x.overview?.text ?? x.summary}</p>
              {x.overview?.disclosure && (
                <p className="text-[11px] text-muted">
                  {x.overview.disclosure}
                </p>
              )}
            </Section>
          )}

          {x && x.features.length > 0 && (
            <Section title="Good to know">
              <dl className="grid grid-cols-[6.5rem_1fr] gap-x-3 gap-y-1 text-xs">
                {x.features.map((g) => (
                  <div key={g.name} className="contents">
                    <dt className="text-muted">{g.name}</dt>
                    <dd>{g.items.join(", ")}</dd>
                  </div>
                ))}
              </dl>
            </Section>
          )}

          {(p.rating !== null ||
            (x && (x.reviewSummary || x.reviews.length > 0))) && (
            <Section
              title={
                p.rating !== null
                  ? `Reviews · ★ ${p.rating.toFixed(1)}${p.ratingCount !== null ? ` from ${p.ratingCount.toLocaleString("en")}` : ""}`
                  : "Reviews"
              }
            >
              {x?.reviewSummary && (
                <div className="rounded-lg bg-surface-2/60 p-2.5 text-xs">
                  <p className="whitespace-pre-line">{x.reviewSummary.text}</p>
                  {x.reviewSummary.disclosure && (
                    <p className="mt-1 text-[11px] text-muted">
                      {x.reviewSummary.disclosure}
                    </p>
                  )}
                </div>
              )}
              {x?.reviews.slice(0, 2).map((r, i) => (
                <div key={i} className="text-xs">
                  <p className="line-clamp-3">&ldquo;{r.text}&rdquo;</p>
                  <p className="mt-0.5 text-muted">
                    {r.rating !== null &&
                      `${"★".repeat(Math.round(r.rating))} · `}
                    {r.authorUrl ? (
                      <a
                        href={r.authorUrl}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="hover:text-accent"
                      >
                        {r.authorName ?? "A reviewer"}
                      </a>
                    ) : (
                      (r.authorName ?? "A reviewer")
                    )}
                    {r.relativeTime && ` · ${r.relativeTime}`}
                  </p>
                </div>
              ))}
            </Section>
          )}

          {p.weekdayHours.length === 7 && (
            <Section title="Hours">
              <ul className="grid grid-cols-1 gap-x-4 text-xs sm:grid-cols-2">
                {p.weekdayHours.map((line, i) => (
                  <li
                    key={line}
                    className={
                      i === todayIndex ? "font-semibold text-fg" : "text-muted"
                    }
                  >
                    {line}
                  </li>
                ))}
              </ul>
            </Section>
          )}

          <Section title="Getting there">
            <div className="space-y-1 text-xs">
              {travel && <p>{travel}</p>}
              {p.address && (
                <p className="flex gap-1.5 text-muted">
                  <MapPinIcon className="mt-px size-3.5 shrink-0" />
                  {p.address}
                </p>
              )}
              {x?.phone && (
                <p className="text-muted">
                  Phone:{" "}
                  <a
                    href={`tel:${x.phone.replace(/\s+/g, "")}`}
                    className="text-fg hover:text-accent"
                  >
                    {x.phone}
                  </a>
                </p>
              )}
            </div>
          </Section>
        </div>

        <div className="space-y-2 border-t border-border px-4 py-3">
          <div className="flex flex-wrap items-center gap-2 text-sm">
            {plans !== "loading" && (
              <AddToPlan
                item={{
                  type: "place",
                  name: p.name,
                  notes: [p.address, p.sourceUrl].filter(Boolean).join(" · "),
                }}
                returnTo={returnTo}
                plans={plans}
                openUp
              />
            )}
            <a
              href={p.sourceUrl}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-flex h-10 items-center rounded-lg bg-accent px-3 font-semibold text-accent-fg hover:opacity-90"
            >
              Directions
            </a>
            {x?.phone && (
              <a
                href={`tel:${x.phone.replace(/\s+/g, "")}`}
                className="inline-flex h-10 items-center rounded-lg border border-border px-3 hover:border-accent"
              >
                Call
              </a>
            )}
            {p.websiteUrl && (
              <a
                href={p.websiteUrl}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex h-10 items-center rounded-lg border border-border px-3 hover:border-accent"
              >
                Website
              </a>
            )}
          </div>
          <p className="text-[11px] text-muted">
            {p.photo?.authorName ? `Photo: ${p.photo.authorName} · ` : ""}
            Details from Google Maps
          </p>
        </div>
      </div>
    </dialog>
  );
}

function Section({
  title,
  children,
}: {
  title: string;
  children: React.ReactNode;
}) {
  return (
    <section className="space-y-1.5">
      <h3 className="text-[11px] font-semibold uppercase tracking-wide text-muted">
        {title}
      </h3>
      {children}
    </section>
  );
}

/** "About 6 min walk (450 m away)" or "About 18 min drive (4.2 km away)": estimated from distance, and said so. */
function travelEstimate(meters: number, country: string): string {
  const walk = meters <= 1200;
  const minutes = walk
    ? Math.max(2, Math.ceil(meters / 75))
    : Math.ceil(meters / 350) + 10;
  return `About ${minutes} min ${walk ? "walk" : "drive"} (${distanceLabel(meters, country)} away, estimated from distance)`;
}

/** "₹400–1,400 per person" from the provider's price range. */
function priceRangeLabel(range: {
  min: number | null;
  max: number | null;
  currency: string;
}): string {
  const money = (n: number) => {
    try {
      return new Intl.NumberFormat("en", {
        style: "currency",
        currency: range.currency,
        maximumFractionDigits: 0,
      }).format(n);
    } catch {
      return `${n} ${range.currency}`;
    }
  };
  if (range.min !== null && range.max !== null)
    return `${money(range.min)}–${money(range.max).replace(/^[^\d]+/, "")} per person`;
  return `${range.min !== null ? `From ${money(range.min)}` : `Up to ${money(range.max!)}`} per person`;
}

/** Plays the closing animation, then closes (immediately when the viewer prefers reduced motion). */
function animateClose(dialog: HTMLDialogElement) {
  if (!dialog.open || dialog.hasAttribute("data-closing")) return;
  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
    dialog.close();
    return;
  }
  dialog.setAttribute("data-closing", "");
  let finished = false;
  const finish = () => {
    if (finished) return;
    finished = true;
    dialog.removeEventListener("animationend", onEnd);
    dialog.removeAttribute("data-closing");
    dialog.close();
  };
  const onEnd = (e: AnimationEvent) => {
    if (e.target === dialog) finish(); // ignore animations inside the dialog
  };
  dialog.addEventListener("animationend", onEnd);
  // Never leave it stuck open if the animation doesn't run (e.g. styles not loaded).
  window.setTimeout(finish, 250);
}

function Combinations({
  experienceId,
  ideaTitle,
  occasion,
  country,
  city,
  area,
  position,
  steps,
  signedIn,
  cuisine,
}: {
  experienceId: string;
  ideaTitle: string;
  occasion: string | null;
  country: string;
  city: string | null;
  area: string | null;
  position: Position | null;
  steps: { label: string; placeSearch: string; minutes: number }[];
  signedIn: boolean;
  cuisine: string | null;
}) {
  const router = useRouter();
  const [startTime, setStartTime] = useState("19:00");
  const [date, setDate] = useState(() =>
    new Date().toLocaleDateString("en-CA"),
  );
  const [saving, startSaving] = useTransition();
  const [showAll, setShowAll] = useState(false);
  const hasMovie = steps.some((s) => s.placeSearch.includes("movie"));
  const [movies, setMovies] = useState<NowShowing[]>([]);
  const [movieId, setMovieId] = useState("");
  const movie = movies.find((m) => m.id === movieId) ?? null;

  useEffect(() => {
    if (!hasMovie) return;
    let cancelled = false;
    cached("now-showing", () => getNowShowing()).then((list) => {
      if (!cancelled) setMovies(list);
    });
    return () => {
      cancelled = true;
    };
  }, [hasMovie]);

  const requestKey = JSON.stringify([
    "combination",
    experienceId,
    country,
    city,
    area,
    position,
    startTime,
    cuisine,
  ]);
  const [answer, setAnswer] = useState<{
    key: string;
    result: CombinationResponse | null;
  } | null>(null);
  const [savedState, setSaved] = useState<{
    key: string;
    index: number;
    planId?: string;
    error?: string;
  } | null>(null);

  useEffect(() => {
    let cancelled = false;
    cached(requestKey, () =>
      findCombination({
        experienceId,
        country,
        city,
        area,
        latitude: position?.latitude ?? null,
        longitude: position?.longitude ?? null,
        startTime,
        cuisine,
      }),
    ).then((r) => {
      if (!cancelled) setAnswer({ key: requestKey, result: r });
    });
    return () => {
      cancelled = true;
    };
  }, [requestKey, experienceId, country, city, area, position, startTime, cuisine]);

  const loading = answer?.key !== requestKey;
  const result = loading ? null : answer!.result;
  // A saved message belongs to the combination it was saved from.
  const saved = savedState?.key === requestKey ? savedState : null;

  if (!loading && result && !result.available && !result.provider) return null;

  const save = (index: number) => {
    const option = result?.options[index];
    if (!option) return;
    if (!signedIn) {
      router.push(
        `/login?next=${encodeURIComponent(window.location.pathname)}`,
      );
      return;
    }
    startSaving(async () => {
      const outcome = await saveCombinationAsPlan({
        title: ideaTitle,
        occasion,
        date,
        stops: option.stops.map((s) => ({
          label: s.label,
          name:
            movie && s.place.place.name && s.label === "Movie"
              ? `${movie.title} at ${s.place.place.name}`
              : s.place.place.name,
          startsAt: s.startsAt,
          endsAt: s.endsAt,
          address: s.place.place.address,
          mapsUrl: s.place.place.sourceUrl,
        })),
      });
      if (outcome.ok)
        setSaved({ key: requestKey, index, planId: outcome.planId });
      else if (outcome.signedOut)
        router.push(
          `/login?next=${encodeURIComponent(window.location.pathname)}`,
        );
      else setSaved({ key: requestKey, index, error: outcome.error });
    });
  };

  return (
    <section aria-labelledby="combinations" className="space-y-2">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2
          id="combinations"
          className="text-base font-semibold tracking-tight"
        >
          Plan it: {steps.map((s) => s.label.toLowerCase()).join(" → ")}
        </h2>
        <div className="flex flex-wrap items-center gap-1.5 text-xs text-muted">
          {hasMovie && (
            <select
              value={movieId}
              onChange={(e) => setMovieId(e.target.value)}
              aria-label="Movie"
              className="h-8 max-w-56 rounded-lg border border-border bg-surface px-2 text-xs"
            >
              <option value="">Any movie in theatres</option>
              {movies.map((m) => (
                <option key={m.id} value={m.id}>
                  {m.title}
                </option>
              ))}
            </select>
          )}
          <input
            type="date"
            value={date}
            onChange={(e) => setDate(e.target.value)}
            aria-label="Date"
            className="h-8 rounded-lg border border-border bg-surface px-2 text-xs"
          />
          <select
            value={startTime}
            onChange={(e) => setStartTime(e.target.value)}
            aria-label="Start time"
            className="h-8 rounded-lg border border-border bg-surface px-2 text-xs"
          >
            {[
              "17:00",
              "17:30",
              "18:00",
              "18:30",
              "19:00",
              "19:30",
              "20:00",
              "20:30",
              "21:00",
            ].map((t) => (
              <option key={t} value={t}>
                from {formatClock(t)}
              </option>
            ))}
          </select>
        </div>
      </div>

      {loading ? (
        <div className="space-y-2">
          {Array.from({ length: 3 }, (_, i) => (
            <div key={i} className="h-16 animate-pulse rounded-xl bg-surface" />
          ))}
        </div>
      ) : !result ? (
        <p className="rounded-xl border border-border bg-surface p-3 text-sm text-muted">
          Combinations couldn&apos;t be loaded right now.
        </p>
      ) : (
        <>
          <ol className="space-y-2">
            {result.options
              .slice(0, showAll ? undefined : 3)
              .map((option, index) => (
                <li
                  key={index}
                  className="flex flex-wrap items-center gap-x-3 gap-y-2 rounded-xl border border-border bg-surface p-2.5"
                >
                  {option.stops.map((stop, i) => (
                    <div
                      key={stop.label}
                      className="flex min-w-0 flex-1 basis-56 items-center gap-2"
                    >
                      {i > 0 && stop.travelFromPrevious && (
                        <span
                          className="shrink-0 text-xs text-muted"
                          title="Estimated from the distance between the places"
                        >
                          {stop.travelFromPrevious.mode === "walk"
                            ? "🚶"
                            : "🚗"}{" "}
                          {stop.travelFromPrevious.minutes}m →
                        </span>
                      )}
                      <div className="relative size-10 shrink-0 overflow-hidden rounded-md bg-surface-2">
                        {stop.place.place.photo && (
                          <Image
                            src={`/place-photo?name=${encodeURIComponent(stop.place.place.photo.name)}`}
                            alt=""
                            fill
                            sizes="40px"
                            className="object-cover"
                          />
                        )}
                      </div>
                      <div className="min-w-0 text-xs">
                        <p className="truncate font-semibold text-accent">
                          {formatClock(stop.startsAt)}{" "}
                          {stop.label === "Movie" && movie
                            ? movie.title
                            : stop.label}
                          {stop.timeNote && (
                            <span className="font-normal text-muted">
                              {" "}
                              (pick a show around then)
                            </span>
                          )}
                        </p>
                        <p
                          className="truncate text-sm font-medium"
                          title={stop.place.place.name}
                        >
                          <a
                            href={stop.place.place.sourceUrl}
                            target="_blank"
                            rel="noopener noreferrer"
                            className="hover:text-accent"
                          >
                            {stop.place.place.name}
                          </a>
                        </p>
                        <p className="truncate text-muted">
                          {[
                            stop.place.place.rating !== null
                              ? `★ ${stop.place.place.rating.toFixed(1)}`
                              : null,
                            stop.place.place.category,
                          ]
                            .filter(Boolean)
                            .join(" · ")}
                          {stop.label === "Movie" &&
                            stop.place.place.websiteUrl && (
                              <>
                                {" · "}
                                <a
                                  href={stop.place.place.websiteUrl}
                                  target="_blank"
                                  rel="noopener noreferrer"
                                  className="text-accent hover:underline"
                                >
                                  showtimes
                                </a>
                              </>
                            )}
                        </p>
                      </div>
                    </div>
                  ))}
                  <div className="flex shrink-0 items-center gap-2">
                    {saved?.index === index && saved.planId ? (
                      <Link
                        href={`/plans/${saved.planId}`}
                        className="text-xs font-medium text-accent hover:underline"
                      >
                        Saved · open plan
                      </Link>
                    ) : (
                      <button
                        type="button"
                        disabled={saving}
                        onClick={() => save(index)}
                        className="h-8 rounded-lg border border-accent px-3 text-xs font-semibold text-accent hover:bg-accent hover:text-accent-fg disabled:opacity-60"
                      >
                        + Plan
                      </button>
                    )}
                    {saved?.index === index && saved.error && (
                      <span role="alert" className="text-xs text-danger">
                        {saved.error}
                      </span>
                    )}
                  </div>
                </li>
              ))}
          </ol>
          {result.options.length > 3 && (
            <button
              type="button"
              onClick={() => setShowAll((s) => !s)}
              className="text-xs font-medium text-accent hover:underline"
            >
              {showAll
                ? "Show fewer options"
                : `Show ${result.options.length - 3} more options`}
            </button>
          )}
          {movie && (
            <p className="text-xs text-muted">
              Whether {movie.title} is playing at a particular cinema isn&apos;t
              confirmed: Scoutzo has no showtime feed yet, so check the
              cinema&apos;s site.
            </p>
          )}
          <p className="text-xs text-muted">
            {result.notes.join(" ")}{" "}
            {steps.some((s) => s.placeSearch.includes("movie")) && (
              <Link
                href="/releases?when=now"
                className="text-accent hover:underline"
              >
                What&apos;s in theatres
              </Link>
            )}
          </p>
        </>
      )}
    </section>
  );
}

/** The provider lists hours Monday first; JavaScript's week starts on Sunday. */
function todaysHours(lines: readonly string[]): string | null {
  if (lines.length !== 7) return null;
  const line = lines[(new Date().getDay() + 6) % 7];
  return line.includes(": ") ? line.slice(line.indexOf(": ") + 2) : line;
}

/** Words, not currency symbols: the place's currency can differ from the viewer's (e.g. a US visitor in Hyderabad). */
const priceWords = [
  "Free",
  "Inexpensive",
  "Moderate",
  "Expensive",
  "Very expensive",
];

function priceLabel(level: number | null): string | null {
  return level === null ? null : (priceWords[level] ?? null);
}

function distanceLabel(meters: number, country: string): string {
  if (country === "US") {
    const miles = meters / 1609.344;
    return miles < 0.1
      ? "nearby"
      : `${miles < 10 ? miles.toFixed(1) : Math.round(miles)} mi`;
  }
  return meters < 1000
    ? `${Math.round(meters / 10) * 10} m`
    : `${(meters / 1000).toFixed(meters < 10_000 ? 1 : 0)} km`;
}

function compact(n: number): string {
  return n >= 1000 ? `${(n / 1000).toFixed(n >= 10_000 ? 0 : 1)}k` : String(n);
}

/** "19:30" → "7:30 pm". */
function formatClock(hhmm: string): string {
  const [h, m] = hhmm.split(":").map(Number);
  return `${h % 12 === 0 ? 12 : h % 12}${m ? `:${String(m).padStart(2, "0")}` : ""} ${h < 12 ? "am" : "pm"}`;
}

function capitalise(text: string): string {
  return text.charAt(0).toUpperCase() + text.slice(1);
}
