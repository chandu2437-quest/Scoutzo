"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import { SearchIcon } from "./icons";
import { cached, chip, PlaceCard } from "./idea-places";
import { RemoveMark } from "./applied-chip";
import { LoadError } from "./load-error";
import { ShowMoreList } from "./show-more-list";
import { appendPage } from "@/lib/workspace";
import {
  noPlaceFilters,
  PlaceToolbar,
  type PlaceFilters,
} from "./place-toolbar";

type Choice = { code: string; name: string };

/** Page copy, shortcut tiles and collections per category (spec figures 8 and 9). */
const texts = {
  restaurants: {
    headline: "Find your next great meal",
    placeholder: "Cuisine or dish, e.g. biryani",
    shortcutsLabel: "Cuisines",
    shortcutCodes: [
      "south-indian",
      "north-indian",
      "italian",
      "chinese",
      "cafe",
    ],
    collectionsHeading: "Collections",
    collections: [
      {
        name: "Date night",
        query: "romantic restaurant",
        hint: "Romantic places for two",
      },
      {
        name: "Budget friendly",
        query: "affordable restaurant",
        hint: "Good food that's easy on the wallet",
      },
      {
        name: "Outdoor dining",
        query: "outdoor seating restaurant",
        hint: "Rooftops, gardens and terraces",
      },
    ],
  },
  activities: {
    headline: "Find something fun to do",
    placeholder: "Activity or place, e.g. go karting",
    shortcutsLabel: "Kinds of activity",
    shortcutCodes: ["outdoors", "games", "culture", "music", "active"],
    collectionsHeading: "Popular kinds of fun",
    collections: [
      {
        name: "Comedy shows",
        query: "comedy club",
        hint: "Stand-up and open mics",
      },
      {
        name: "Live music",
        query: "live music venue",
        hint: "Gigs, bands and open stages",
      },
      {
        name: "Escape rooms",
        query: "escape room",
        hint: "Puzzles for friends and family",
      },
    ],
  },
} as const;

type Position = { latitude: number; longitude: number };

/**
 * The Restaurants and Activities pages: real places near the viewer (or in an area they type), narrowed by a cuisine or a
 * kind of activity. Each category/kind/area/position is one provider search, kept in this tab for 10 minutes; the filters
 * run on the loaded results, so changing them costs nothing.
 */
export function PlacesBrowser({
  category,
  country,
  kinds,
  favourites = [],
  initialQuery = null,
}: {
  category: "restaurants" | "activities";
  country: string;
  /** Cuisines for restaurants, kinds of activity for activities. */
  kinds: Choice[];
  /** The viewer's saved cuisines (restaurants only), offered first. */
  favourites?: string[];
  /** From the header search (?q=): a cuisine or kind when it names one, otherwise searched as typed. */
  initialQuery?: string | null;
}) {
  const typed = initialQuery?.trim() || null;
  const named = typed
    ? kinds.find(
        (k) =>
          k.code === typed.toLowerCase() ||
          k.name.toLowerCase() === typed.toLowerCase(),
      )
    : undefined;
  const [position, setPosition] = useState<Position | null>(null);
  const [locating, setLocating] = useState(false);
  const [ready, setReady] = useState(false);
  const [area, setArea] = useState<string | null>(null);
  const copy = texts[category];
  const [whatInput, setWhatInput] = useState(initialQuery ?? "");
  const shortcuts = [
    ...favourites
      .map((code) => kinds.find((k) => k.code === code))
      .filter((k): k is Choice => !!k),
    ...copy.shortcutCodes
      .map((code) => kinds.find((k) => k.code === code))
      .filter((k): k is Choice => !!k),
  ].filter((k, i, all) => all.findIndex((x) => x.code === k.code) === i);
  const [kind, setKind] = useState<string | null>(named?.code ?? null);
  const [attempt, setAttempt] = useState(0);
  const [sort, setSort] = useState<"match" | "nearest" | "rated">("match");
  const [query, setQuery] = useState<string | null>(named ? null : typed);
  const clearQuery = () => {
    setQuery(null);
    setWhatInput("");
    // Keep the address honest: drop ?q= once the typed search is no longer what's shown.
    if (window.location.search.includes("q="))
      window.history.replaceState(null, "", window.location.pathname);
  };
  const pick = (code: string | null) => {
    setKind(code);
    clearQuery();
  };
  const [filters, setFilters] = useState<PlaceFilters>(noPlaceFilters);

  const locate = useCallback(() => {
    if (!navigator.geolocation) return;
    setLocating(true);
    navigator.geolocation.getCurrentPosition(
      (p) => {
        setLocating(false);
        setPosition({
          latitude: Math.round(p.coords.latitude * 1000) / 1000,
          longitude: Math.round(p.coords.longitude * 1000) / 1000,
        });
        setArea(null);
      },
      () => setLocating(false),
      { maximumAge: 10 * 60 * 1000, timeout: 15_000 },
    );
  }, []);

  // Use the position straight away only if the browser already allows it; never prompt on page load.
  useEffect(() => {
    let cancelled = false;
    (async () => {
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

  // Retry is a new request (the attempt is part of the key), so a cached "couldn't be loaded" isn't replayed.
  const requestKey = JSON.stringify([
    "browse",
    category,
    query ?? kind,
    area,
    position,
    attempt,
  ]);
  const [answer, setAnswer] = useState<{
    key: string;
    result: BrowsePlacesResponse | null;
  } | null>(null);

  useEffect(() => {
    if (!ready) return;
    let cancelled = false;
    cached(requestKey, () =>
      browsePlaces({
        category,
        kind,
        query,
        area,
        latitude: position?.latitude ?? null,
        longitude: position?.longitude ?? null,
      }),
    ).then((result) => {
      if (!cancelled) setAnswer({ key: requestKey, result });
    });
    return () => {
      cancelled = true;
    };
  }, [ready, requestKey, category, kind, query, area, position, attempt]);

  const loading = !ready || answer?.key !== requestKey;
  const result = loading ? null : answer!.result;
  // Activities start with a kind that suits the hour, chosen by the API: show it as selected.
  const selectedKind = query ? null : (kind ?? result?.kind ?? null);
  // Favourites and the usual shortcuts first, then every other option, on one scrolling line; the one showing leads.
  const ordered = [
    ...kinds.filter((k) => k.code === selectedKind),
    ...[...shortcuts, ...kinds.filter((k) => !shortcuts.some((s) => s.code === k.code))].filter((k) => k.code !== selectedKind),
  ];
  const nearMe = position !== null && area === null;

  // Further pages of this search, one per "Load more" tap (each is one more provider search).
  const [more, setMore] = useState<{ key: string; places: BrowsePlacesResponse["places"]; cursor: string | null; status: "idle" | "busy" | "failed" } | null>(null);
  const further = more?.key === requestKey ? more : null;
  const places = useMemo(() => appendPage(result?.places ?? [], further?.places ?? [], (p) => p.place.externalId), [result, further]);
  const nextCursor = further ? further.cursor : (result?.nextCursor ?? null);
  const loadMore = () => {
    if (!nextCursor || further?.status === "busy") return;
    const key = requestKey;
    const before = further?.places ?? [];
    setMore({ key, places: before, cursor: nextCursor, status: "busy" });
    browsePlaces({ category, kind, query, area, latitude: position?.latitude ?? null, longitude: position?.longitude ?? null, cursor: nextCursor }).then((page) =>
      // An answer for a search the page has moved on from is dropped when read (the key no longer matches).
      setMore((current) =>
        current?.key !== key
          ? current
          : page
            ? { key, places: appendPage(before, page.places, (p) => p.place.externalId), cursor: page.nextCursor ?? null, status: "idle" }
            : { key, places: before, cursor: nextCursor, status: "failed" },
      ),
    );
  };

  const filtered = places.filter(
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
  // Sorting re-orders what's loaded (no new search). "Best match" keeps the provider's order (nearest first near you).
  const shown =
    sort === "rated"
      ? [...filtered].sort(
          (a, b) =>
            (b.place.rating ?? 0) - (a.place.rating ?? 0) ||
            (b.place.ratingCount ?? 0) - (a.place.ratingCount ?? 0),
        )
      : sort === "nearest"
        ? [...filtered].sort(
            (a, b) =>
              (a.distanceMeters ?? Infinity) - (b.distanceMeters ?? Infinity),
          )
        : filtered;

  return (
    <div className="space-y-6">
      <h1 className="text-gradient w-fit text-2xl font-bold tracking-tight">{copy.headline}</h1>
      {/* One bar: what (dish, cuisine or activity) · area · Near me · Filters; then one line of shortcuts. */}
      <PlaceToolbar
        lead={
          <form
            role="search"
            onSubmit={(e) => {
              e.preventDefault();
              const value = whatInput.replace(/\s+/g, " ").trim().slice(0, 60);
              const named = value
                ? kinds.find(
                    (k) =>
                      k.name.toLowerCase() === value.toLowerCase() ||
                      k.code === value.toLowerCase(),
                  )
                : undefined;
              if (named) pick(named.code);
              else if (value) {
                setKind(null);
                setQuery(value);
              }
            }}
            className="flex min-w-0 flex-1"
          >
            <label className="flex h-9 min-w-0 flex-1 items-center gap-2 rounded-lg border border-border bg-surface px-3 focus-within:border-accent">
              <SearchIcon className="size-4 shrink-0 text-muted" />
              <input
                value={whatInput}
                onChange={(e) => setWhatInput(e.target.value)}
                placeholder={copy.placeholder}
                maxLength={60}
                aria-label={copy.placeholder}
                className="w-full min-w-0 bg-transparent text-sm outline-none"
              />
            </label>
          </form>
        }
        country={country}
        area={area}
        onArea={setArea}
        nearMe={nearMe}
        locating={locating}
        onLocate={locate}
        hasPosition={position !== null}
        filters={filters}
        onFilters={setFilters}
      >
        {query && (
          <span className="inline-flex h-9 shrink-0 items-center gap-1 rounded-full bg-accent px-3 text-[13px] font-medium whitespace-nowrap text-accent-fg">
            “{query}”
            <button
              type="button"
              onClick={clearQuery}
              aria-label={`Clear the search for ${query}`}
              className="-mr-1.5 grid size-7 place-items-center rounded-full hover:bg-black/15"
            >
              ×
            </button>
          </span>
        )}
        {ordered.map((k) => (
          <button
            key={k.code}
            type="button"
            aria-pressed={selectedKind === k.code}
            onClick={() => pick(selectedKind === k.code ? null : k.code)}
            className={chip(selectedKind === k.code)}
          >
            {k.name}
            {/* Restaurants can go back to all cuisines; activities always show one kind. */}
            {category === "restaurants" && selectedKind === k.code && <RemoveMark />}
          </button>
        ))}
      </PlaceToolbar>

      {!loading && result && !result.available && !result.provider ? (
        <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
          {result.note}
        </p>
      ) : (
        <section aria-labelledby="results" className="space-y-3">
          <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1.5">
            <h2
              id="results"
              className="min-w-0 truncate text-base font-semibold tracking-tight"
            >
              {result
                ? `${result.title} ${result.near ?? ""}`.trim()
                : "Finding places…"}
            </h2>
            {result?.provider && places.length > 0 && (
              <div className="flex items-center gap-2 text-xs text-muted">
                <div
                  role="radiogroup"
                  aria-label="Sort"
                  className="flex rounded-full bg-surface p-0.5"
                >
                  {(
                    [
                      ["match", "Best match"],
                      ...(position ? [["nearest", "Nearest"]] : []),
                      ["rated", "Top rated"],
                    ] as const
                  ).map(([code, label]) => (
                    <button
                      key={code}
                      type="button"
                      role="radio"
                      aria-checked={sort === code}
                      onClick={() => setSort(code as typeof sort)}
                      className={`h-8 rounded-full px-3 whitespace-nowrap ${sort === code ? "bg-accent font-medium text-accent-fg" : "hover:text-fg"}`}
                    >
                      {label}
                    </button>
                  ))}
                </div>
                <span className="whitespace-nowrap">
                  {shown.length === places.length
                    ? shown.length
                    : `${shown.length} of ${places.length}`}{" "}
                  · {result.provider}
                </span>
              </div>
            )}
          </div>
          {loading ? (
            <ul
              className="grid grid-cols-2 gap-3 sm:grid-cols-3 sm:gap-4 lg:grid-cols-4"
              aria-label="Loading places"
            >
              {Array.from({ length: 10 }, (_, i) => (
                <li
                  key={i}
                  className="h-60 animate-pulse rounded-xl bg-surface"
                />
              ))}
            </ul>
          ) : result === null ? (
            <LoadError
              message="Places couldn't be loaded right now."
              onRetry={() => {
                setAnswer(null);
                setAttempt((a) => a + 1);
              }}
            />
          ) : result.places.length === 0 ? (
            <LoadError
              message={result.note ?? "Nothing found."}
              onRetry={
                result.near === null
                  ? undefined
                  : () => {
                      setAnswer(null);
                      setAttempt((a) => a + 1);
                    }
              }
            />
          ) : shown.length === 0 ? (
            <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
              No places match those filters.
            </p>
          ) : (
            <ShowMoreList
              key={sort}
              initial={12}
              className="grid grid-cols-2 gap-3 sm:grid-cols-3 sm:gap-4 lg:grid-cols-4"
              after={
                nextCursor ? (
                  <button
                    type="button"
                    onClick={loadMore}
                    disabled={further?.status === "busy"}
                    className="mx-auto flex h-10 w-fit items-center rounded-full border border-border bg-surface px-5 text-sm font-medium hover:border-accent hover:text-accent disabled:opacity-60"
                  >
                    {further?.status === "busy" ? "Loading more…" : further?.status === "failed" ? "Couldn't load more. Try again" : "Load more"}
                  </button>
                ) : null
              }
            >
              {shown.map((p) => (
                <li key={p.place.externalId}>
                  <PlaceCard item={p} country={country} />
                </li>
              ))}
            </ShowMoreList>
          )}
        </section>
      )}
      {/* Collections (spec figure): each is one typed search when opened. */}
      <section aria-labelledby="collections" className="space-y-2">
        <h2 id="collections" className="text-lg font-semibold tracking-tight">
          {copy.collectionsHeading}
        </h2>
        <ul className="grid grid-cols-1 gap-3 sm:grid-cols-3 sm:gap-4">
          {copy.collections.map((c) => (
            <li key={c.query}>
              <button
                type="button"
                onClick={() => {
                  setKind(null);
                  setQuery(c.query);
                  setWhatInput(c.query);
                  window.scrollTo({ top: 0, behavior: "smooth" });
                }}
                className="flex h-20 w-full flex-col justify-center rounded-xl border border-border bg-gradient-to-br from-accent/12 to-transparent px-4 text-left transition hover:border-accent"
              >
                <span className="text-base font-semibold">{c.name} →</span>
                <span className="text-xs text-muted">{c.hint}</span>
              </button>
            </li>
          ))}
        </ul>
      </section>
    </div>
  );
}
