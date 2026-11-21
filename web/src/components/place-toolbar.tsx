"use client";

import { useState } from "react";
import { AppliedButton, RemoveMark } from "./applied-chip";
import { FilterMenu } from "./filter-menu";
import { CrosshairIcon, SearchIcon } from "./icons";

export type PlaceFilters = {
  openNow: boolean;
  minRating: number | null;
  maxPriceLevel: number | null;
  maxDistanceMeters: number | null;
};

export const noPlaceFilters: PlaceFilters = {
  openNow: false,
  minRating: null,
  maxPriceLevel: null,
  maxDistanceMeters: null,
};

export const filterChip = (on: boolean) =>
  `inline-flex h-9 shrink-0 items-center gap-1 whitespace-nowrap rounded-full border px-3.5 text-[13px] transition ${on ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent"}`;

/**
 * The compact toolbar for every places page (idea pages, Restaurants, Activities): one line for where (area search,
 * Near me) and a Filters button whose menu holds open now / rating / price / distance; then one scrolling line of chips
 * (`children`: cuisines or kinds, plus what's applied). Filters run on the loaded results, so they cost nothing.
 */
export function PlaceToolbar({
  country,
  area,
  onArea,
  nearMe,
  locating,
  onLocate,
  hasPosition,
  filters,
  onFilters,
  children,
  lead,
}: {
  country: string;
  area: string | null;
  onArea: (area: string | null) => void;
  nearMe: boolean;
  locating: boolean;
  onLocate: () => void;
  hasPosition: boolean;
  filters: PlaceFilters;
  onFilters: (filters: PlaceFilters) => void;
  children?: React.ReactNode;
  /**
   * A page's own "what" search (Restaurants / Activities), shown first. The area box then sits beside it on wider screens
   * and moves into the Filters menu on phones, so search, location and filters stay one line.
   */
  lead?: React.ReactNode;
}) {
  const [input, setInput] = useState(area ?? "");
  const set = (patch: Partial<PlaceFilters>) =>
    onFilters({ ...filters, ...patch });
  const active = [
    filters.openNow,
    filters.minRating !== null,
    filters.maxPriceLevel !== null,
    filters.maxDistanceMeters !== null,
  ].filter(Boolean).length;
  const filterChips = (
    <>
      <button
        type="button"
        aria-pressed={filters.openNow}
        onClick={() => set({ openNow: !filters.openNow })}
        className={filterChip(filters.openNow)}
      >
        Open now
        {filters.openNow && <RemoveMark />}
      </button>
      <button
        type="button"
        aria-pressed={filters.minRating === 4}
        onClick={() => set({ minRating: filters.minRating === 4 ? null : 4 })}
        className={filterChip(filters.minRating === 4)}
      >
        ★ 4+
        {filters.minRating === 4 && <RemoveMark />}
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
              maxPriceLevel: filters.maxPriceLevel === p.level ? null : p.level,
            })
          }
          className={filterChip(filters.maxPriceLevel === p.level)}
        >
          {p.name}
          {filters.maxPriceLevel === p.level && <RemoveMark />}
        </button>
      ))}
      {hasPosition &&
        [1000, 3000].map((m) => (
          <button
            key={m}
            type="button"
            aria-pressed={filters.maxDistanceMeters === m}
            onClick={() =>
              set({
                maxDistanceMeters: filters.maxDistanceMeters === m ? null : m,
              })
            }
            className={filterChip(filters.maxDistanceMeters === m)}
          >
            ≤{" "}
            {m >= 1000
              ? country === "US"
                ? `${(m / 1609).toFixed(1)} mi`
                : `${m / 1000} km`
              : `${m} m`}
            {filters.maxDistanceMeters === m && <RemoveMark />}
          </button>
        ))}
      {active > 0 && (
        <button
          type="button"
          onClick={() => onFilters(noPlaceFilters)}
          className="text-xs text-accent hover:underline"
        >
          Clear filters
        </button>
      )}
    </>
  );

  return (
    <section
      aria-label="Where, what and filters"
      className="sticky top-14 z-10 -mx-4 space-y-2 border-b border-border bg-bg/90 px-4 py-2 backdrop-blur sm:-mx-6 sm:px-6"
    >
      <div className="flex items-center gap-1.5 sm:gap-2">
        {lead}
        <form
          className={`min-w-0 items-center gap-1.5 ${lead ? "hidden w-52 sm:flex lg:w-64" : "flex flex-1"}`}
          onSubmit={(e) => {
            e.preventDefault();
            onArea(input.trim() || null);
          }}
        >
          <label className="flex h-9 min-w-0 flex-1 items-center gap-2 rounded-lg border border-border bg-surface px-3 focus-within:border-accent">
            <SearchIcon className="size-4 shrink-0 text-muted" />
            <input
              value={input}
              onChange={(e) => setInput(e.target.value)}
              placeholder={`Area, e.g. ${country === "IN" ? "Gachibowli" : "Downtown"}`}
              maxLength={100}
              aria-label="Area to search in"
              className="w-full min-w-0 bg-transparent text-sm outline-none"
            />
          </label>
          {!lead && (
            <button
              type="submit"
              className="hidden h-9 rounded-lg bg-accent px-3 text-sm font-semibold text-accent-fg hover:opacity-90 sm:block"
            >
              Go
            </button>
          )}
        </form>
        <button
          type="button"
          onClick={() => {
            setInput("");
            onLocate();
          }}
          disabled={locating}
          title="Use my location (only for this search, never stored)"
          aria-label={locating ? "Locating" : "Near me"}
          className={`inline-flex h-9 shrink-0 items-center gap-1.5 rounded-lg border px-2.5 text-sm disabled:opacity-60 ${nearMe ? "border-accent text-accent" : "border-border hover:border-accent"}`}
        >
          <CrosshairIcon className="size-4" />
          <span className="hidden sm:inline">
            {locating ? "Locating…" : "Near me"}
          </span>
        </button>
        <FilterMenu active={active}>
          {lead && (
            <form
              className="flex w-full gap-1.5 sm:hidden"
              onSubmit={(e) => {
                e.preventDefault();
                onArea(input.trim() || null);
              }}
            >
              <input
                value={input}
                onChange={(e) => setInput(e.target.value)}
                placeholder={`Area, e.g. ${country === "IN" ? "Gachibowli" : "Downtown"}`}
                maxLength={100}
                aria-label="Area to search in"
                className="h-9 min-w-0 flex-1 rounded-lg border border-border bg-surface px-3 text-sm outline-none focus:border-accent"
              />
              <button
                type="submit"
                className="h-9 rounded-lg bg-accent px-3 text-sm font-semibold text-accent-fg"
              >
                Go
              </button>
            </form>
          )}
          {filterChips}
        </FilterMenu>
      </div>

      {/* One line, scrolling sideways: what's applied (an area), then the cuisines or kinds. */}
      <div className="-mx-4 flex items-center gap-1.5 overflow-x-auto px-4 pb-0.5 [scrollbar-width:none] sm:-mx-6 sm:px-6">
        {area && (
          <span className="inline-flex h-9 shrink-0 items-center gap-1 rounded-full bg-accent px-3 text-[13px] font-medium whitespace-nowrap text-accent-fg">
            In {area}
            <button
              type="button"
              onClick={() => {
                setInput("");
                onArea(null);
              }}
              aria-label={`Stop searching in ${area}`}
              className="-mr-1.5 grid size-7 place-items-center rounded-full hover:bg-black/15"
            >
              ×
            </button>
          </span>
        )}
        {/* Filters that are on, always visible here (the menu may be closed), each removable. */}
        {filters.openNow && <AppliedButton label="Open now" onRemove={() => set({ openNow: false })} />}
        {filters.minRating !== null && <AppliedButton label={`★ ${filters.minRating}+`} onRemove={() => set({ minRating: null })} />}
        {filters.maxPriceLevel !== null && (
          <AppliedButton label={filters.maxPriceLevel === 1 ? "Inexpensive" : "≤ Moderate"} onRemove={() => set({ maxPriceLevel: null })} />
        )}
        {filters.maxDistanceMeters !== null && (
          <AppliedButton
            label={`≤ ${country === "US" ? `${(filters.maxDistanceMeters / 1609).toFixed(1)} mi` : `${filters.maxDistanceMeters / 1000} km`}`}
            onRemove={() => set({ maxDistanceMeters: null })}
          />
        )}
        {children}
      </div>
    </section>
  );
}
