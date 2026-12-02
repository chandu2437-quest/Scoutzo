"use client";

import { track } from "@/components/usage-tracker";
import Image from "next/image";
import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useMemo, useReducer, useRef, useState } from "react";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import { findShowtimes, type ShowtimesResponse } from "@/app/actions/showtimes";
import { cached } from "@/components/idea-places";
import { Poster } from "@/components/poster";
import { handoffKey } from "@/lib/experience-plan";
import {
  anchorOf,
  appendPage,
  conflicts,
  defaultScope,
  distanceText,
  picksStorageKey,
  picksToDraft,
  radiusStops,
  readSavedPicks,
  searchKey,
  searchPointFor,
  workspaceReducer,
  type Explore,
  type Pick,
  type SectionScope,
  type SectionSpec,
  type WorkspaceState,
} from "@/lib/workspace";
import { ExternalIcon } from "@/components/icons";

export type WorkspaceFilm = { id: string; title: string; posterPath: string | null; note: string | null };

type Place = BrowsePlacesResponse["places"][number];
type Unit = "miles" | "km";

/** Places shown per section before "Show more" (the rest of the loaded results; then "Load more" asks the provider for the next page). */
const FirstPlaces = 6;
/** Films shown before "Show more". */
const FirstFilms = 12;

/**
 * An occasion's results straight away (spec V3 §3, §7): films, cinemas, food and things to do as sections, a pick in one
 * re-centring the others, and a plan summary (desktop rail, phone bar + sheet) that hands the picks to the Plan Builder.
 * Everything shown comes from the providers; nothing is booked or timed here except by provider showtimes on request.
 */
export function OccasionWorkspace({
  occasion,
  planName,
  sections,
  films,
  city,
  country,
  unit,
  date,
  note,
}: {
  occasion: string;
  planName: string;
  sections: SectionSpec[];
  /** Films per films-section id (now showing near you, streaming in your country…). */
  films: Record<string, WorkspaceFilm[]>;
  city: string;
  country: string;
  unit: Unit;
  /** Today in the viewer's zone, "YYYY-MM-DD". */
  date: string;
  note?: string;
}) {
  const router = useRouter();
  const [state, dispatch] = useReducer(workspaceReducer, undefined, (): WorkspaceState => ({
    picks: [],
    explore: { mode: "city", label: city },
    exploreAt: 0,
    revision: 0,
    scopes: {},
  }));
  const [sheetOpen, setSheetOpen] = useState(false);

  // Picks survive a reload for a day on this device (guests too); nothing is sent anywhere until "Make it a plan".
  const restored = useRef(false);
  useEffect(() => {
    if (restored.current) return;
    restored.current = true;
    try {
      const picks = readSavedPicks(localStorage.getItem(picksStorageKey(occasion)), Date.now());
      if (picks.length > 0) dispatch({ type: "restore", picks });
    } catch {
      /* storage blocked: start empty */
    }
  }, [occasion]);
  useEffect(() => {
    if (!restored.current) return;
    try {
      localStorage.setItem(picksStorageKey(occasion), JSON.stringify({ savedAt: Date.now(), picks: state.picks }));
    } catch {
      /* storage blocked: picks last for this visit */
    }
  }, [occasion, state.picks]);

  const anchor = anchorOf(state.picks, state.exploreAt);
  const warnings = useMemo(() => new Map(conflicts(state.picks, unit).map((c) => [c.id, c.reason])), [state.picks, unit]);
  const toggle = (pick: Omit<Pick, "locked" | "at">) => dispatch({ type: "toggle", pick, now: Date.now() });

  const makePlan = () => {
    const draft = picksToDraft(planName, state.picks, state.explore.mode === "area" ? state.explore.label : city, 2, date);
    try {
      localStorage.setItem(handoffKey, JSON.stringify(draft));
    } catch {
      return;
    }
    track("plan_started", "occasion");
    router.push("/plans/new?handoff=1");
  };

  const summary = (
    <PlanSummary
      picks={state.picks}
      warnings={warnings}
      anchor={anchor}
      onLock={(id) => dispatch({ type: "lock", id })}
      onRemove={(id) => dispatch({ type: "remove", id })}
      onPlan={makePlan}
      date={date}
    />
  );

  return (
    <div className="lg:grid lg:grid-cols-[minmax(0,1fr)_28%] lg:items-start lg:gap-6">
      <div className="flex min-w-0 flex-col gap-4 sm:gap-6">
        <ExploreBar explore={state.explore} city={city} onChange={(explore) => dispatch({ type: "explore", explore, now: Date.now() })} anchor={anchor} />
        <div className="grid grid-cols-[minmax(0,1fr)] gap-4 sm:gap-6 xl:grid-cols-2 [&>*]:min-w-0">
          {sections.map((section) =>
            section.kind === "films" ? (
              <FilmSection
                key={section.id}
                section={section}
                films={films[section.id] ?? []}
                picked={state.picks.filter((p) => p.sectionId === section.id).map((p) => p.id)}
                onToggle={toggle}
              />
            ) : (
              <PlaceSection
                key={section.id}
                section={section}
                state={state}
                country={country}
                unit={unit}
                warnings={warnings}
                onToggle={toggle}
                onScope={(scope) => dispatch({ type: "scope", sectionId: section.id, scope })}
              />
            ),
          )}
        </div>
        {note && <p className="text-xs text-muted">{note}</p>}
      </div>

      {/* Desktop: the plan summary stays in view. */}
      <aside aria-label="Your plan" className="hidden lg:sticky lg:top-20 lg:block">
        {summary}
      </aside>

      {/* Phones: a sticky bar with the count; the summary opens as a bottom sheet. */}
      <div className="fixed inset-x-0 bottom-0 z-30 border-t border-border bg-bg/95 px-4 py-2 backdrop-blur lg:hidden">
        <button
          type="button"
          onClick={() => setSheetOpen(true)}
          className="flex h-11 w-full items-center justify-between rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg"
        >
          <span>{state.picks.length === 0 ? "Pick anything to start a plan" : `${state.picks.length} picked`}</span>
          <span>
            Review <span aria-hidden>↑</span>
          </span>
        </button>
      </div>
      {sheetOpen && (
        <div role="dialog" aria-modal="true" aria-label="Your plan" className="fixed inset-0 z-40 flex items-end bg-black/40 lg:hidden" onClick={() => setSheetOpen(false)}>
          <div className="max-h-[80vh] w-full overflow-y-auto rounded-t-2xl bg-bg p-4" onClick={(e) => e.stopPropagation()}>
            <div className="mb-2 flex justify-end">
              <button type="button" onClick={() => setSheetOpen(false)} className="h-11 rounded-lg px-3 text-sm text-muted hover:text-fg">
                Close
              </button>
            </div>
            {summary}
          </div>
        </div>
      )}
      <div className="h-16 lg:hidden" aria-hidden />
    </div>
  );
}

/** Where browsing starts: your city, near you (this visit only) or another area. Never changes your saved location. */
function ExploreBar({ explore, city, onChange, anchor }: { explore: Explore; city: string; onChange: (e: Explore) => void; anchor: Pick | null }) {
  const [typing, setTyping] = useState(false);
  const [text, setText] = useState("");
  const [locating, setLocating] = useState<"idle" | "busy" | "denied">("idle");
  const chip = (on: boolean) =>
    `inline-flex h-11 shrink-0 items-center rounded-full border px-4 text-sm transition sm:h-9 ${on ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent hover:text-accent"}`;

  const nearMe = () => {
    if (!navigator.geolocation) return setLocating("denied");
    setLocating("busy");
    navigator.geolocation.getCurrentPosition(
      (p) => {
        setLocating("idle");
        onChange({ mode: "me", label: "Near me", point: { latitude: p.coords.latitude, longitude: p.coords.longitude } });
      },
      () => setLocating("denied"),
      { maximumAge: 600_000, timeout: 10_000 },
    );
  };

  return (
    <section aria-label="Where to look" className="flex flex-wrap items-center gap-2">
      <span className="text-sm text-muted">Explore</span>
      <button type="button" aria-pressed={explore.mode === "city"} onClick={() => onChange({ mode: "city", label: city })} className={chip(explore.mode === "city")}>
        {city}
      </button>
      <button type="button" aria-pressed={explore.mode === "me"} onClick={nearMe} className={chip(explore.mode === "me")}>
        {locating === "busy" ? "Locating…" : "Near me"}
      </button>
      {typing ? (
        <form
          className="flex items-center gap-1"
          onSubmit={(e) => {
            e.preventDefault();
            const area = text.replace(/\s+/g, " ").trim().slice(0, 60);
            if (area) onChange({ mode: "area", label: area });
            setTyping(false);
          }}
        >
          <label className="sr-only" htmlFor="explore-area">
            Area, neighbourhood or postcode
          </label>
          <input
            id="explore-area"
            autoFocus
            value={text}
            onChange={(e) => setText(e.target.value)}
            placeholder="Area or postcode"
            className="h-11 w-44 rounded-full border border-border bg-surface px-4 text-sm sm:h-9"
          />
          <button type="submit" className="h-11 rounded-full bg-accent px-4 text-sm font-medium text-accent-fg sm:h-9">
            Go
          </button>
        </form>
      ) : (
        <button type="button" aria-pressed={explore.mode === "area"} onClick={() => setTyping(true)} className={chip(explore.mode === "area")}>
          {explore.mode === "area" ? explore.label : "Another area…"}
        </button>
      )}
      {locating === "denied" && <span className="text-xs text-muted">Location isn&apos;t available; pick an area instead.</span>}
      {anchor && (
        <span className="text-xs text-muted">
          Other sections are centred on <span className="font-medium text-fg">{anchor.title}</span>.
        </span>
      )}
    </section>
  );
}

function FilmSection({
  section,
  films,
  picked,
  onToggle,
}: {
  section: SectionSpec;
  films: WorkspaceFilm[];
  picked: string[];
  onToggle: (p: Omit<Pick, "locked" | "at">) => void;
}) {
  const [all, setAll] = useState(false);
  const shown = all ? films : films.slice(0, FirstFilms);
  return (
    <section aria-labelledby={`s-${section.id}`} className="space-y-2 xl:col-span-2">
      <SectionHead id={section.id} title={section.title} hint={section.hint} count={films.length} />
      {films.length === 0 ? (
        <Empty>No films to show here right now.</Empty>
      ) : (
        <>
          <ul className="grid grid-cols-3 gap-3 sm:grid-cols-4 lg:grid-cols-6">
            {shown.map((f) => {
              const on = picked.includes(f.id);
              return (
                <li key={f.id} className="min-w-0">
                  <button
                    type="button"
                    aria-pressed={on}
                    onClick={() =>
                      onToggle({
                        sectionId: section.id,
                        id: f.id,
                        title: f.title,
                        kind: "movie",
                        stepLabel: section.stepLabel,
                        point: null,
                        image: f.posterPath ? { type: "poster", value: f.posterPath } : null,
                      })
                    }
                    className={`block w-full overflow-hidden rounded-lg text-left ring-2 transition focus-visible:outline-none focus-visible:ring-accent ${on ? "ring-accent" : "ring-transparent hover:ring-border"}`}
                  >
                    <div className="relative">
                      <Poster id={f.id} title={f.title} path={f.posterPath} sizes="(min-width: 1024px) 10vw, 30vw" />
                      {on && <span className="absolute top-1 right-1 rounded-full bg-accent px-2 py-0.5 text-xs font-semibold text-accent-fg">Picked</span>}
                    </div>
                    <span className="mt-1 line-clamp-2 block text-[13px] leading-tight font-medium">{f.title}</span>
                    {f.note && <span className="block text-xs text-muted">{f.note}</span>}
                  </button>
                  <Link href={`/title/${f.id}`} className="text-xs text-accent hover:underline">
                    Details
                  </Link>
                </li>
              );
            })}
          </ul>
          {films.length > shown.length && <MoreButton onClick={() => setAll(true)} count={films.length - shown.length} />}
        </>
      )}
    </section>
  );
}

type Loaded = { key: string; status: "loading" } | { key: string; status: "done"; result: BrowsePlacesResponse | null };

function PlaceSection({
  section,
  state,
  country,
  unit,
  warnings,
  onToggle,
  onScope,
}: {
  section: SectionSpec;
  state: WorkspaceState;
  country: string;
  unit: Unit;
  warnings: Map<string, string>;
  onToggle: (p: Omit<Pick, "locked" | "at">) => void;
  onScope: (scope: SectionScope) => void;
}) {
  const scope = state.scopes[section.id] ?? defaultScope;
  const key = searchKey(section, state.picks, state.explore, state.exploreAt, scope);
  const where = searchPointFor(section, state.picks, state.explore, state.exploreAt, scope);
  const [loaded, setLoaded] = useState<Loaded>({ key: "", status: "loading" });
  const [retry, setRetry] = useState(0);
  const [all, setAll] = useState(false);
  const [whereOpen, setWhereOpen] = useState(false);
  // Further pages for this search, asked for one at a time ("Load more"): each is one more provider search.
  const [more, setMore] = useState<{ key: string; places: Place[]; cursor: string | null; status: "idle" | "busy" | "failed" }>({
    key: "",
    places: [],
    cursor: null,
    status: "idle",
  });
  const latest = useRef(key);
  const input = {
    category: section.category ?? ("restaurants" as const),
    kind: section.query ? null : (section.activityKind ?? null),
    query: section.query ?? null,
    area: where.area,
    latitude: where.point?.latitude ?? null,
    longitude: where.point?.longitude ?? null,
    radiusKm: where.radiusKm,
  };

  // Refresh only when this section's own search point changes; an answer for an older point is thrown away.
  useEffect(() => {
    latest.current = key;
    let live = true;
    const search = () => browsePlaces(input);
    Promise.resolve().then(() => live && setLoaded({ key, status: "loading" }));
    (retry > 0 ? search() : cached(`ws:${key}`, search)).then((result) => {
      if (live && latest.current === key) {
        setLoaded({ key, status: "done", result });
        setAll(false);
      }
    });
    return () => {
      live = false;
    };
    // input is derived from key
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, retry]);

  const picked = state.picks.find((p) => p.sectionId === section.id);
  const result = loaded.key === key && loaded.status === "done" ? loaded.result : undefined;
  const further = more.key === key ? more : null;
  const places = useMemo(
    () => appendPage(result?.places ?? [], further?.places ?? [], (p) => p.place.externalId),
    [result, further],
  );
  const nextCursor = further ? further.cursor : (result?.nextCursor ?? null);
  const shown = all ? places : places.slice(0, FirstPlaces);

  const loadMore = () => {
    if (!nextCursor || further?.status === "busy") return;
    const before = further?.places ?? [];
    setMore({ key, places: before, cursor: nextCursor, status: "busy" });
    browsePlaces({ ...input, cursor: nextCursor }).then((page) => {
      if (latest.current !== key) return; // the section moved on: this page belongs to an older search
      setMore(
        page
          ? { key, places: appendPage(before, page.places, (p) => p.place.externalId), cursor: page.nextCursor ?? null, status: "idle" }
          : { key, places: before, cursor: nextCursor, status: "failed" },
      );
    });
  };

  const stops = radiusStops(unit);
  const radiusLabel = where.radiusKm ? (stops.find((s) => s.km === where.radiusKm)?.label ?? `${where.radiusKm} km`) : null;
  // The API says when a distance couldn't be applied (no centre to measure from).
  const radiusIgnored = result != null && where.radiusKm != null && result.radiusKm == null && result.available;

  return (
    <section aria-labelledby={`s-${section.id}`} aria-busy={result === undefined} className="min-w-0 space-y-2">
      <div className="flex items-center justify-between gap-2">
        <h2 id={`s-${section.id}`} className="text-lg font-semibold tracking-tight">
          {section.title} {places.length ? <span className="text-sm font-normal text-muted">{places.length}</span> : null}
        </h2>
        <button
          type="button"
          aria-expanded={whereOpen}
          aria-controls={`w-${section.id}`}
          onClick={() => setWhereOpen((o) => !o)}
          className="flex h-11 min-w-0 items-center gap-1 rounded-lg px-2 text-xs text-muted hover:text-accent sm:h-9"
        >
          <span className="sr-only">Where {section.title} looks: </span>
          <span className="truncate">
            Near {where.near}
            {radiusLabel ? ` · within ${radiusLabel}` : ""}
          </span>
          <span aria-hidden>{whereOpen ? "▴" : "▾"}</span>
        </button>
      </div>
      {whereOpen && (
        <SectionWhere
          id={`w-${section.id}`}
          title={section.title}
          scope={scope}
          explore={state.explore}
          anchor={anchorOf(state.picks, state.exploreAt)}
          ownAnchor={anchorOf(state.picks, state.exploreAt)?.sectionId === section.id}
          stops={stops}
          radiusUsable={where.area === null}
          onChange={onScope}
        />
      )}
      {radiusIgnored && <p className="text-xs text-muted">The distance couldn&apos;t be applied here; showing places in {where.near}.</p>}
      {picked && !places.some((p) => p.place.externalId === picked.id) && (
        <p className="rounded-lg border border-accent/40 bg-accent/5 px-3 py-2 text-sm">
          Picked: <span className="font-medium">{picked.title}</span>
          {warnings.get(picked.id) && <span className="block text-xs text-warn">{warnings.get(picked.id)}</span>}
        </p>
      )}
      {result === undefined ? (
        <ul className="grid gap-2" aria-label="Loading">
          {Array.from({ length: 3 }, (_, i) => (
            <li key={i} className="h-20 animate-pulse rounded-xl bg-surface-2" />
          ))}
        </ul>
      ) : result === null ? (
        <Empty>
          These couldn&apos;t be loaded right now.{" "}
          <button type="button" onClick={() => setRetry((n) => n + 1)} className="text-accent hover:underline">
            Retry
          </button>
        </Empty>
      ) : !result.available ? (
        <Empty>{result.note ?? "Places aren't available right now."}</Empty>
      ) : places.length === 0 ? (
        <Empty>
          {result.radiusKm != null && radiusLabel
            ? `Nothing found within ${radiusLabel} of ${where.near}. Try a wider distance.`
            : `Nothing found near ${where.near}. Try another area.`}
        </Empty>
      ) : (
        <>
          <ul className="grid grid-cols-[minmax(0,1fr)] gap-2">
            {shown.map((p) => (
              <li key={p.place.externalId}>
                <PlaceRow
                  item={p}
                  unit={unit}
                  country={country}
                  on={picked?.id === p.place.externalId}
                  locked={!!picked?.locked && picked.id !== p.place.externalId}
                  warning={picked?.id === p.place.externalId ? warnings.get(p.place.externalId) : undefined}
                  onToggle={() =>
                    onToggle({
                      sectionId: section.id,
                      id: p.place.externalId,
                      title: p.place.name,
                      kind: section.stepKind,
                      stepLabel: section.stepLabel,
                      point: p.place.latitude != null && p.place.longitude != null ? { latitude: p.place.latitude, longitude: p.place.longitude } : null,
                      image: p.place.photo ? { type: "place", value: p.place.photo.name } : null,
                    })
                  }
                />
              </li>
            ))}
          </ul>
          {places.length > shown.length ? (
            <MoreButton onClick={() => setAll(true)} count={places.length - shown.length} />
          ) : nextCursor ? (
            <button
              type="button"
              onClick={loadMore}
              disabled={further?.status === "busy"}
              className="h-11 rounded-lg border border-border px-4 text-sm hover:border-accent hover:text-accent disabled:opacity-60"
            >
              {further?.status === "busy" ? "Loading more…" : further?.status === "failed" ? "Couldn't load more. Try again" : "Load more"}
            </button>
          ) : places.length > FirstPlaces ? (
            <p className="text-xs text-muted">That&apos;s everything {result.provider ?? "the provider"} has for this search.</p>
          ) : null}
          {result.provider && <p className="text-[11px] text-muted">Results from {result.provider}</p>}
        </>
      )}
    </section>
  );
}

/**
 * Where one section looks, apart from the rest (spec V3 §7): around the picks (the default), the explore location, or its
 * own area; and how far, in the viewer's unit. Changing it searches that section again and nothing else.
 */
function SectionWhere({
  id,
  title,
  scope,
  explore,
  anchor,
  ownAnchor,
  stops,
  radiusUsable,
  onChange,
}: {
  id: string;
  title: string;
  scope: SectionScope;
  explore: Explore;
  anchor: Pick | null;
  /** The centre pick is in this section, so "around my picks" already means the explore location here. */
  ownAnchor: boolean;
  stops: { label: string; km: number }[];
  /** False when the section searches a typed area by name: there is no centre to measure from. */
  radiusUsable: boolean;
  onChange: (scope: SectionScope) => void;
}) {
  const [text, setText] = useState(scope.area ?? "");
  const committed = scope.radiusKm == null ? stops.length : Math.max(0, stops.findIndex((s) => s.km === scope.radiusKm));
  const [drag, setDrag] = useState<number | null>(null);
  const at = drag ?? committed;
  const label = at >= stops.length ? "Any distance" : `Within ${stops[at].label}`;
  const commit = (value: number | null = drag) => {
    clearTimeout(keyTimer.current);
    if (value === null) return;
    if (value !== committed) onChange({ ...scope, radiusKm: value >= stops.length ? null : stops[value].km });
    setDrag(null);
  };
  // Arrow keys move one stop at a time: search once the keys rest, not at every stop on the way.
  const keyTimer = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);
  const commitSoon = (value: number) => {
    clearTimeout(keyTimer.current);
    keyTimer.current = setTimeout(() => commit(value), 450);
  };
  useEffect(() => () => clearTimeout(keyTimer.current), []);
  const chip = (on: boolean) =>
    `inline-flex h-11 max-w-full items-center rounded-full border px-4 text-sm transition sm:h-9 ${on ? "border-accent bg-accent text-accent-fg" : "border-border bg-bg hover:border-accent hover:text-accent"}`;
  const exploreLabel = explore.mode === "me" ? "Near me" : explore.label;

  return (
    <div id={id} role="group" aria-label={`Where ${title} looks`} className="space-y-3 rounded-xl border border-border bg-surface p-3">
      <div className="flex flex-wrap items-center gap-2">
        <button type="button" aria-pressed={scope.where === "auto"} onClick={() => onChange({ ...scope, where: "auto", area: null })} className={chip(scope.where === "auto")}>
          <span className="truncate">{anchor && !ownAnchor ? `Around ${anchor.title}` : "Around my picks"}</span>
        </button>
        {anchor && !ownAnchor && (
          <button type="button" aria-pressed={scope.where === "explore"} onClick={() => onChange({ ...scope, where: "explore", area: null })} className={chip(scope.where === "explore")}>
            <span className="truncate">{exploreLabel}</span>
          </button>
        )}
        <form
          className="flex min-w-0 items-center gap-1"
          onSubmit={(e) => {
            e.preventDefault();
            const area = text.replace(/\s+/g, " ").trim().slice(0, 60);
            if (area) onChange({ ...scope, where: "area", area });
          }}
        >
          <label className="sr-only" htmlFor={`${id}-area`}>
            Another area for {title}
          </label>
          <input
            id={`${id}-area`}
            value={text}
            onChange={(e) => setText(e.target.value)}
            placeholder="Another area"
            className={`h-11 w-36 min-w-0 rounded-full border bg-bg px-4 text-sm sm:h-9 ${scope.where === "area" ? "border-accent" : "border-border"}`}
          />
          <button type="submit" className="h-11 rounded-full border border-border px-3 text-sm hover:border-accent hover:text-accent sm:h-9">
            Go
          </button>
        </form>
      </div>
      {radiusUsable ? (
        <div className="flex items-center gap-3">
          <label htmlFor={`${id}-radius`} className="shrink-0 text-sm text-muted">
            Distance
          </label>
          <input
            id={`${id}-radius`}
            type="range"
            min={0}
            max={stops.length}
            step={1}
            value={at}
            aria-valuetext={label}
            onChange={(e) => setDrag(Number(e.target.value))}
            onPointerUp={() => commit()}
            onKeyUp={(e) => commitSoon(Number(e.currentTarget.value))}
            onBlur={() => commit()}
            className="h-11 min-w-0 flex-1 cursor-pointer accent-[var(--accent)]"
          />
          <output htmlFor={`${id}-radius`} className="w-24 shrink-0 text-right text-sm font-medium">
            {label}
          </output>
        </div>
      ) : (
        <p className="text-xs text-muted">A typed area is searched by name, so a distance isn&apos;t used. Pick &ldquo;Around my picks&rdquo; to set one.</p>
      )}
      <p className="text-[11px] text-muted">Only this section changes. Distances are straight-line.</p>
    </div>
  );
}

function PlaceRow({
  item,
  unit,
  on,
  locked,
  warning,
  onToggle,
}: {
  item: Place;
  unit: Unit;
  country: string;
  on: boolean;
  locked: boolean;
  warning?: string;
  onToggle: () => void;
}) {
  const p = item.place;
  const price = p.priceLevel ? "$".repeat(Math.min(4, p.priceLevel)) : null;
  const facts = [
    p.rating ? `★ ${p.rating.toFixed(1)}${p.ratingCount ? ` (${p.ratingCount.toLocaleString("en")})` : ""}` : null,
    price,
    item.distanceMeters != null ? distanceText(item.distanceMeters, unit) : null,
    p.availabilityStatus === "open" ? "Open now" : p.availabilityStatus === "closed" ? "Closed now" : null,
  ].filter(Boolean);
  return (
    <div className={`flex items-center gap-3 rounded-xl border p-2 transition ${on ? "border-accent bg-accent/5" : "border-border bg-surface"}`}>
      <div className="relative size-16 shrink-0 overflow-hidden rounded-lg bg-surface-2">
        {p.photo && <Image src={`/place-photo?name=${encodeURIComponent(p.photo.name)}`} alt="" fill sizes="64px" className="object-cover" unoptimized />}
      </div>
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-medium">{p.name}</p>
        <p className="truncate text-xs text-muted">{[p.category, ...facts].filter(Boolean).join(" · ")}</p>
        {warning && <p className="text-xs text-warn">{warning}</p>}
        <a href={p.sourceUrl} target="_blank" rel="noopener noreferrer" className="text-xs text-accent hover:underline">
          Google Maps <ExternalIcon />
        </a>
      </div>
      <button
        type="button"
        aria-pressed={on}
        disabled={locked}
        title={locked ? "Your pick here is locked" : undefined}
        onClick={onToggle}
        className={`h-11 shrink-0 rounded-lg px-3 text-sm font-medium transition disabled:opacity-50 ${on ? "bg-accent text-accent-fg" : "border border-border hover:border-accent hover:text-accent"}`}
      >
        {on ? "Picked ✓" : "Pick"}
      </button>
    </div>
  );
}

function PlanSummary({
  picks,
  warnings,
  anchor,
  onLock,
  onRemove,
  onPlan,
  date,
}: {
  picks: Pick[];
  warnings: Map<string, string>;
  anchor: Pick | null;
  onLock: (id: string) => void;
  onRemove: (id: string) => void;
  onPlan: () => void;
  date: string;
}) {
  const film = picks.find((p) => p.kind === "movie" && !p.point);
  const cinema = picks.find((p) => p.sectionId === "cinemas" && p.point);
  return (
    <div className="space-y-3 rounded-xl border border-border bg-surface p-4">
      <h2 className="text-base font-semibold">Your plan</h2>
      {picks.length === 0 ? (
        <p className="text-sm text-muted">Pick a film, a place or both, in any order. Picking a place re-centres the other sections on it.</p>
      ) : (
        <ul className="space-y-2">
          {[...picks]
            .sort((a, b) => a.at - b.at)
            .map((p) => (
              <li key={`${p.sectionId}:${p.id}`} className="rounded-lg border border-border bg-bg p-2">
                <p className="text-[11px] font-medium uppercase tracking-wide text-muted">
                  {p.stepLabel}
                  {anchor?.id === p.id ? " · centre" : ""}
                </p>
                <p className="text-sm font-medium">{p.title}</p>
                {warnings.get(p.id) && <p className="text-xs text-warn">{warnings.get(p.id)}</p>}
                <div className="mt-1 flex gap-3 text-xs">
                  <button type="button" onClick={() => onLock(p.id)} aria-pressed={p.locked} className="h-8 text-accent hover:underline">
                    {p.locked ? "Locked · unlock" : "Lock"}
                  </button>
                  {!p.locked && (
                    <button type="button" onClick={() => onRemove(p.id)} className="h-8 text-muted hover:text-fg">
                      Remove
                    </button>
                  )}
                </div>
              </li>
            ))}
        </ul>
      )}
      {film && cinema && <Showtimes film={film} cinema={cinema} date={date} />}
      <button
        type="button"
        disabled={picks.length === 0}
        onClick={onPlan}
        className="h-11 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg disabled:opacity-50"
      >
        Make it a plan
      </button>
      <p className="text-[11px] text-muted">Opens the Plan Builder to set times and save. Nothing is booked.</p>
    </div>
  );
}

/** Showtimes near the picked cinema, from the showtimes provider, only when asked (each request counts against its quota). */
function Showtimes({ film, cinema, date }: { film: Pick; cinema: Pick; date: string }) {
  const [state, setState] = useState<{ key: string; result: ShowtimesResponse | null } | "loading" | null>(null);
  const key = `${film.id}|${cinema.id}|${date}`;
  const shown = state && state !== "loading" && state.key === key ? state.result : undefined;
  const load = () => {
    setState("loading");
    findShowtimes({ itemId: film.id, date, latitude: cinema.point!.latitude, longitude: cinema.point!.longitude }).then((result) =>
      setState({ key, result }),
    );
  };
  if (shown === undefined) {
    return (
      <button type="button" onClick={load} disabled={state === "loading"} className="h-11 w-full rounded-lg border border-border text-sm hover:border-accent hover:text-accent">
        {state === "loading" ? "Checking showtimes…" : `Showtimes for ${film.title} near ${cinema.title}`}
      </button>
    );
  }
  if (!shown || !shown.supported || shown.cinemas.length === 0) {
    return (
      <p className="text-xs text-muted">
        {shown?.note ?? "Showtimes aren't available from our provider for this film here."} Check {cinema.title}&apos;s own site.
      </p>
    );
  }
  return (
    <div className="space-y-1 text-sm">
      <p className="text-[11px] font-medium uppercase tracking-wide text-muted">Showtimes {shown.isTestData ? "(test data)" : ""}</p>
      {shown.cinemas.slice(0, 3).map((c) => (
        <div key={c.id}>
          <p className="font-medium">{c.name}</p>
          {c.formats.map((f) => (
            <p key={f.name} className="text-xs text-muted">
              {f.name}: {f.times.map((t) => t.start.slice(11, 16)).join(", ")}
            </p>
          ))}
        </div>
      ))}
      <p className="text-[11px] text-muted">From {shown.provider}; book on the cinema&apos;s site.</p>
    </div>
  );
}

function SectionHead({ id, title, hint, count }: { id: string; title: string; hint?: string; count: number | null }) {
  return (
    <div className="flex items-baseline justify-between gap-2">
      <h2 id={`s-${id}`} className="text-lg font-semibold tracking-tight">
        {title} {count ? <span className="text-sm font-normal text-muted">{count}</span> : null}
      </h2>
      {hint && <span className="truncate text-xs text-muted">{hint}</span>}
    </div>
  );
}

function MoreButton({ onClick, count }: { onClick: () => void; count: number }) {
  return (
    <button type="button" onClick={onClick} className="h-11 rounded-lg border border-border px-4 text-sm hover:border-accent hover:text-accent">
      Show {count} more
    </button>
  );
}

function Empty({ children }: { children: React.ReactNode }) {
  return <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">{children}</p>;
}
