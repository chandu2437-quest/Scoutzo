"use client";

import { useCallback, useEffect, useState } from "react";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import { cached, chip, CuisinePicker, PlaceCard } from "./idea-places";
import { noPlaceFilters, PlaceToolbar, type PlaceFilters } from "./place-toolbar";

type Choice = { code: string; name: string };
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
  signedIn,
  initialQuery = null,
}: {
  category: "restaurants" | "activities";
  country: string;
  /** Cuisines for restaurants, kinds of activity for activities. */
  kinds: Choice[];
  /** The viewer's saved cuisines (restaurants only), offered first. */
  favourites?: string[];
  signedIn: boolean;
  /** From the header search (?q=): a cuisine or kind when it names one, otherwise searched as typed. */
  initialQuery?: string | null;
}) {
  const typed = initialQuery?.trim() || null;
  const named = typed ? kinds.find((k) => k.code === typed.toLowerCase() || k.name.toLowerCase() === typed.toLowerCase()) : undefined;
  const [position, setPosition] = useState<Position | null>(null);
  const [locating, setLocating] = useState(false);
  const [ready, setReady] = useState(false);
  const [area, setArea] = useState<string | null>(null);
  const [kind, setKind] = useState<string | null>(named?.code ?? null);
  const [query, setQuery] = useState<string | null>(named ? null : typed);
  const clearQuery = () => {
    setQuery(null);
    // Keep the address honest: drop ?q= once the typed search is no longer what's shown.
    if (window.location.search.includes("q=")) window.history.replaceState(null, "", window.location.pathname);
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
        setPosition({ latitude: Math.round(p.coords.latitude * 1000) / 1000, longitude: Math.round(p.coords.longitude * 1000) / 1000 });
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
      const state = await navigator.permissions?.query({ name: "geolocation" }).then((s) => s.state).catch(() => "prompt");
      if (cancelled) return;
      if (state === "granted") locate();
      setReady(true);
    })();
    return () => {
      cancelled = true;
    };
  }, [locate]);

  const requestKey = JSON.stringify(["browse", category, query ?? kind, area, position]);
  const [answer, setAnswer] = useState<{ key: string; result: BrowsePlacesResponse | null } | null>(null);

  useEffect(() => {
    if (!ready) return;
    let cancelled = false;
    cached(requestKey, () =>
      browsePlaces({ category, kind, query, area, latitude: position?.latitude ?? null, longitude: position?.longitude ?? null }),
    ).then((result) => {
      if (!cancelled) setAnswer({ key: requestKey, result });
    });
    return () => {
      cancelled = true;
    };
  }, [ready, requestKey, category, kind, query, area, position]);

  const loading = !ready || answer?.key !== requestKey;
  const result = loading ? null : answer!.result;
  // Activities start with a kind that suits the hour, chosen by the API: show it as selected.
  const selectedKind = query ? null : (kind ?? result?.kind ?? null);
  const nearMe = position !== null && area === null;

  const shown = (result?.places ?? []).filter(
    (p) =>
      (!filters.openNow || p.place.availabilityStatus === "open") &&
      (filters.minRating === null || (p.place.rating ?? 0) >= filters.minRating) &&
      (filters.maxPriceLevel === null || (p.place.priceLevel !== null && p.place.priceLevel <= filters.maxPriceLevel)) &&
      (filters.maxDistanceMeters === null || (p.distanceMeters !== null && p.distanceMeters <= filters.maxDistanceMeters)),
  );

  return (
    <div className="space-y-6">
      <PlaceToolbar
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
            <button type="button" onClick={clearQuery} aria-label={`Clear the search for ${query}`} className="-mr-1.5 grid size-7 place-items-center rounded-full hover:bg-black/15">
              ×
            </button>
          </span>
        )}
        {category === "restaurants" ? (
          <CuisinePicker cuisines={kinds} favourites={favourites} value={query ? null : kind} onChange={pick} signedIn={signedIn} />
        ) : (
          kinds.map((k) => (
            <button key={k.code} type="button" aria-pressed={selectedKind === k.code} onClick={() => pick(k.code)} className={chip(selectedKind === k.code)}>
              {k.name}
            </button>
          ))
        )}
      </PlaceToolbar>

      {!loading && result && !result.available && !result.provider ? (
        <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">{result.note}</p>
      ) : (
        <section aria-labelledby="results" className="space-y-3">
          <div className="flex items-baseline justify-between gap-3">
            <h2 id="results" className="text-base font-semibold tracking-tight">
              {result ? `${result.title} ${result.near ?? ""}`.trim() : "Finding places…"}
            </h2>
            {result?.provider && result.places.length > 0 && (
              <p className="text-xs text-muted">
                {shown.length === result.places.length ? shown.length : `${shown.length} of ${result.places.length}`} · {result.provider}
              </p>
            )}
          </div>
          {loading ? (
            <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5 2xl:grid-cols-6" aria-label="Loading places">
              {Array.from({ length: 10 }, (_, i) => (
                <li key={i} className="h-60 animate-pulse rounded-xl bg-surface" />
              ))}
            </ul>
          ) : result === null ? (
            <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">Places couldn&apos;t be loaded. Please try again.</p>
          ) : shown.length === 0 ? (
            <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">
              {result.places.length > 0 ? "No places match those filters." : (result.note ?? "Nothing found.")}
            </p>
          ) : (
            <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-4 xl:grid-cols-5 2xl:grid-cols-6">
              {shown.map((p) => (
                <li key={p.place.externalId}>
                  <PlaceCard item={p} country={country} />
                </li>
              ))}
            </ul>
          )}
        </section>
      )}
    </div>
  );
}
