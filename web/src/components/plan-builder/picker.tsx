"use client";

import Image from "next/image";
import { useEffect, useRef, useState, useTransition } from "react";
import {
  builderIdeas,
  builderSaved,
  type PickerOption,
} from "@/app/actions/plan-builder";
import {
  panelMovies,
  searchMoviesPage,
  type PanelOption,
} from "@/app/actions/plan-panel";
import {
  newKey,
  placeholder,
  type BuilderItem,
  type ItemKind,
} from "@/lib/plan-builder";
import { PlacePicker } from "../plan-places";
import { isTmdbPath, tmdbSrc } from "../poster";

/** Results shown per "page" in the picker lists. */
const PageSize = 12;

export type PickerCategory =
  | "restaurants"
  | "movies"
  | "activities"
  | "events"
  | "saved"
  | "ideas"
  | "custom";

export const categories: {
  code: PickerCategory;
  label: string;
  icon: string;
  soon?: boolean;
}[] = [
  { code: "restaurants", label: "Restaurants", icon: "🍽" },
  { code: "movies", label: "Movies", icon: "🎬" },
  { code: "activities", label: "Activities", icon: "🎯" },
  { code: "events", label: "Events", icon: "🎟", soon: true },
  { code: "saved", label: "Saved items", icon: "🔖" },
  { code: "ideas", label: "Ideas", icon: "✦" },
  { code: "custom", label: "Custom item", icon: "✎" },
];

const quick: Record<
  "restaurants" | "activities",
  { kind: ItemKind; titles: string[] }
> = {
  restaurants: {
    kind: "restaurant",
    titles: [
      "Breakfast",
      "Brunch",
      "Lunch",
      "Dinner",
      "Drinks",
      "Dessert",
      "Coffee",
    ],
  },
  activities: {
    kind: "activity",
    titles: ["Bowling", "Walk", "Museum", "Shopping", "Games", "Karaoke"],
  },
};

/** What the sheet is for: adding new steps, or choosing the venue / movie for an existing step. */
export type PickerTarget = { item: BuilderItem } | null;

/**
 * The "Add to plan" sheet: a side drawer on wide screens, a full-height sheet on phones. Picking adds a step (the sheet stays
 * open, so several can be added), or fills the target step and closes. Escape or × closes and focus returns to the opener.
 */
export function PickerSheet({
  category,
  setCategory,
  target,
  area,
  signedIn,
  onAdd,
  onFill,
  onClose,
}: {
  category: PickerCategory;
  setCategory: (c: PickerCategory) => void;
  target: PickerTarget;
  area: string | null;
  signedIn: boolean;
  onAdd: (item: BuilderItem) => void;
  onFill: (key: string, patch: Partial<BuilderItem>) => void;
  onClose: () => void;
}) {
  const panel = useRef<HTMLDivElement>(null);
  const [added, setAdded] = useState<string | null>(null);

  useEffect(() => {
    const opener = document.activeElement as HTMLElement | null;
    panel.current?.focus();
    const onKey = (e: KeyboardEvent) => e.key === "Escape" && onClose();
    document.addEventListener("keydown", onKey);
    const overflow = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    return () => {
      document.removeEventListener("keydown", onKey);
      document.body.style.overflow = overflow;
      opener?.focus?.();
    };
  }, [onClose]);

  const done = (label: string) => {
    setAdded(label);
    setTimeout(() => setAdded((a) => (a === label ? null : a)), 2500);
  };
  const add = (item: BuilderItem) => {
    if (target) {
      onFill(target.item.key, {
        place: item.place,
        refId: item.refId,
        image: item.image,
        title:
          target.item.kind === "movie" || target.item.kind === "custom"
            ? item.title
            : target.item.title,
        kind: item.kind,
      });
      onClose();
      return;
    }
    onAdd(item);
    done(item.title);
  };

  const shown = target
    ? categories.filter((c) => c.code === category)
    : categories;
  return (
    <div
      className="fixed inset-0 z-40 flex justify-end bg-black/40"
      onClick={onClose}
    >
      <div
        ref={panel}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-label={target ? `Choose for ${target.item.title}` : "Add to plan"}
        onClick={(e) => e.stopPropagation()}
        className="flex h-full w-full flex-col bg-bg shadow-2xl outline-none sm:max-w-xl sm:rounded-l-2xl sm:border-l sm:border-border"
        style={{ paddingBottom: "env(safe-area-inset-bottom)" }}
      >
        <div className="flex h-14 shrink-0 items-center justify-between gap-3 border-b border-border px-4">
          <h2 className="truncate text-base font-semibold">
            {target ? `Choose for “${target.item.title}”` : "Add to plan"}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close"
            className="grid size-11 place-items-center rounded-full text-lg text-muted hover:bg-surface"
          >
            ×
          </button>
        </div>
        {!target && (
          <nav
            aria-label="Categories"
            className="flex shrink-0 gap-1.5 overflow-x-auto border-b border-border px-4 py-2 [scrollbar-width:none]"
          >
            {shown.map((c) => (
              <button
                key={c.code}
                type="button"
                onClick={() => setCategory(c.code)}
                aria-pressed={category === c.code}
                className={`inline-flex h-9 shrink-0 items-center gap-1.5 rounded-full px-3 text-sm ${category === c.code ? "bg-accent font-semibold text-accent-fg" : "bg-surface hover:text-accent"}`}
              >
                <span aria-hidden>{c.icon}</span>
                {c.label}
              </button>
            ))}
          </nav>
        )}
        <div className="min-h-0 flex-1 space-y-4 overflow-y-auto p-4">
          {(category === "restaurants" || category === "activities") && (
            <>
              {!target && (
                <div className="space-y-1.5">
                  <p className="text-xs text-muted">
                    Add now, choose the place later
                  </p>
                  <div className="flex flex-wrap gap-1.5">
                    {quick[category].titles.map((t) => (
                      <button
                        key={t}
                        type="button"
                        onClick={() =>
                          add(placeholder(quick[category].kind, t))
                        }
                        className="h-9 rounded-full border border-border px-3 text-sm hover:border-accent"
                      >
                        + {t}
                      </button>
                    ))}
                  </div>
                </div>
              )}
              <PlacePicker
                key={category}
                initialQuery={
                  target && target.item.title !== "Untitled step"
                    ? target.item.title
                    : ""
                }
                initialCategory={category}
                area={area}
                actionLabel={target ? "Choose" : "Add"}
                onPick={async (p) => {
                  add({
                    ...placeholder(p.kind, p.name),
                    place: { placeId: p.placeId, name: p.name, kind: p.kind },
                    image: p.photoName
                      ? { type: "place", value: p.photoName }
                      : null,
                  });
                  return null;
                }}
              />
            </>
          )}
          {category === "movies" && (
            <MoviesList onPick={add} target={!!target} />
          )}
          {category === "events" && (
            <p className="rounded-xl border border-dashed border-border p-6 text-center text-sm text-muted">
              Events are coming soon. We&apos;ll add concerts, shows and sports
              once we have a licensed events feed, never made-up listings.
            </p>
          )}
          {category === "saved" && (
            <OptionsList
              load={builderSaved}
              empty={
                signedIn
                  ? "Nothing saved yet."
                  : "Sign in to see what you've saved."
              }
              onPick={add}
              target={!!target}
            />
          )}
          {category === "ideas" && (
            <OptionsList
              load={builderIdeas}
              empty="No ideas right now."
              onPick={add}
              target={!!target}
            />
          )}
          {category === "custom" && <CustomForm onAdd={add} />}
          {added && (
            <p
              role="status"
              className="sticky bottom-0 rounded-lg bg-accent/15 px-3 py-2 text-sm text-accent"
            >
              ✓ Added “{added}”
            </p>
          )}
        </div>
      </div>
    </div>
  );
}

function optionItem(o: {
  type: "title" | "experience";
  id: string;
  title: string;
  image: PickerOption["image"];
}): BuilderItem {
  return {
    ...placeholder(o.type === "title" ? "movie" : "idea", o.title),
    refId: o.id,
    image: o.image,
    key: newKey(),
  };
}

function Row({
  title,
  note,
  image,
  label,
  onClick,
}: {
  title: string;
  note: string | null;
  image: PickerOption["image"];
  label: string;
  onClick: () => void;
}) {
  return (
    <li className="flex items-center gap-3 p-2">
      <span className="relative h-14 w-10 shrink-0 overflow-hidden rounded-md bg-surface-2">
        {image?.type === "poster" && isTmdbPath(image.value) && (
          <Image
            src={tmdbSrc("poster", image.value)}
            alt=""
            fill
            sizes="40px"
            className="object-cover"
          />
        )}
        {image?.type === "url" && (
          <Image
            src={image.value}
            alt=""
            fill
            sizes="40px"
            className="object-cover"
          />
        )}
      </span>
      <span className="min-w-0 flex-1">
        <span className="block truncate text-sm font-medium">{title}</span>
        {note && (
          <span className="block truncate text-xs text-muted">{note}</span>
        )}
      </span>
      <button
        type="button"
        onClick={onClick}
        className="h-9 shrink-0 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg"
      >
        {label}
      </button>
    </li>
  );
}

function MoviesList({
  onPick,
  target,
}: {
  onPick: (item: BuilderItem) => void;
  target: boolean;
}) {
  const [input, setInput] = useState("");
  const [query, setQuery] = useState<string | null>(null);
  const [groups, setGroups] = useState<
    { heading: string; items: PanelOption[] }[] | null
  >(null);
  const [page, setPage] = useState(1);
  const [hasMore, setHasMore] = useState(false);
  const [failed, setFailed] = useState(false);
  const [pending, start] = useTransition();
  // Each request gets a number; an answer that isn't the newest is dropped (a slow old search never replaces a newer one).
  const latest = useRef(0);
  // Debounced search (300 ms).
  useEffect(() => {
    const t = setTimeout(() => setQuery(input.trim() || null), 300);
    return () => clearTimeout(t);
  }, [input]);
  useEffect(() => {
    const request = ++latest.current;
    start(async () => {
      if (!query) {
        const result = await panelMovies(null);
        if (request !== latest.current) return;
        setGroups(result);
        setHasMore(false);
        setFailed(false);
        return;
      }
      const result = await searchMoviesPage(query, 1);
      if (request !== latest.current) return;
      setFailed(result === null);
      setGroups([
        { heading: `Titles matching “${query}”`, items: result?.items ?? [] },
      ]);
      setPage(1);
      setHasMore(result?.hasMore ?? false);
    });
  }, [query]);
  const more = () => {
    if (!query) return;
    const request = ++latest.current;
    start(async () => {
      const result = await searchMoviesPage(query, page + 1);
      if (request !== latest.current || !result) {
        if (!result) setFailed(true);
        return;
      }
      setGroups((g) =>
        g && g[0]
          ? [
              {
                ...g[0],
                // A title can move between pages while the catalog updates; keep each once.
                items: [
                  ...g[0].items,
                  ...result.items.filter(
                    (m) => !g[0].items.some((x) => x.id === m.id),
                  ),
                ],
              },
            ]
          : g,
      );
      setPage(page + 1);
      setHasMore(result.hasMore);
    });
  };
  return (
    <div className="space-y-3">
      {!target && (
        <button
          type="button"
          onClick={() => onPick(placeholder("movie", "Movie"))}
          className="h-9 rounded-full border border-border px-3 text-sm hover:border-accent"
        >
          + Movie (choose later)
        </button>
      )}
      <input
        value={input}
        onChange={(e) => setInput(e.target.value)}
        maxLength={80}
        placeholder="Search movies and series"
        aria-label="Search movies and series"
        className="h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
      />
      {groups === null || (pending && groups.length === 0) ? (
        <p className="text-sm text-muted">Loading…</p>
      ) : (
        groups.map((g) => (
          <section key={g.heading} className="space-y-1">
            <h3 className="text-xs font-semibold text-muted">{g.heading}</h3>
            {g.items.length === 0 ? (
              <p className="text-sm text-muted">
                {failed ? "Search isn't working right now." : "Nothing found."}
              </p>
            ) : (
              <ul className="divide-y divide-border rounded-lg border border-border">
                {g.items.map((m) => (
                  <Row
                    key={m.id}
                    title={m.title}
                    note={m.note}
                    image={
                      m.posterPath
                        ? { type: "poster", value: m.posterPath }
                        : null
                    }
                    label={target ? "Choose" : "Add"}
                    onClick={() =>
                      onPick(
                        optionItem({
                          type: m.experience ? "experience" : "title",
                          id: m.id,
                          title: m.title,
                          image: m.posterPath
                            ? { type: "poster", value: m.posterPath }
                            : null,
                        }),
                      )
                    }
                  />
                ))}
              </ul>
            )}
          </section>
        ))
      )}
      {query && hasMore && <ShowMore pending={pending} onClick={more} />}
      {query && failed && groups && groups[0]?.items.length > 0 && (
        <p className="text-sm text-muted">
          More results couldn&apos;t be loaded. Try again.
        </p>
      )}
    </div>
  );
}

/** "Show more" under a list; the next page or the next part of what's already loaded. */
function ShowMore({
  pending = false,
  onClick,
  label = "Show more",
}: {
  pending?: boolean;
  onClick: () => void;
  label?: string;
}) {
  return (
    <button
      type="button"
      disabled={pending}
      onClick={onClick}
      className="h-10 w-full rounded-lg border border-border text-sm font-semibold hover:border-accent disabled:opacity-60"
    >
      {pending ? "Loading…" : label}
    </button>
  );
}

function OptionsList({
  load,
  empty,
  onPick,
  target,
}: {
  load: () => Promise<PickerOption[] | null>;
  empty: string;
  onPick: (item: BuilderItem) => void;
  target: boolean;
}) {
  const [options, setOptions] = useState<PickerOption[] | null | "loading">(
    "loading",
  );
  useEffect(() => {
    let current = true;
    load().then(
      (r) => current && setOptions(r),
      () => current && setOptions(null),
    );
    return () => {
      current = false;
    };
  }, [load]);
  const [filter, setFilter] = useState("");
  const [shown, setShown] = useState(PageSize);
  if (options === "loading")
    return <p className="text-sm text-muted">Loading…</p>;
  if (!options || options.length === 0)
    return (
      <p className="rounded-xl border border-dashed border-border p-6 text-center text-sm text-muted">
        {empty}
      </p>
    );
  // Filters what's already loaded (no new requests); accents and case don't matter.
  const fold = (t: string) =>
    t.normalize("NFD").replace(/\p{M}/gu, "").toLowerCase();
  const words = fold(filter).split(/\s+/).filter(Boolean);
  const matching = words.length
    ? options.filter((o) =>
        words.every((w) => fold(`${o.title} ${o.note ?? ""}`).includes(w)),
      )
    : options;
  return (
    <div className="space-y-3">
      {options.length > PageSize && (
        <input
          value={filter}
          onChange={(e) => {
            setFilter(e.target.value);
            setShown(PageSize);
          }}
          maxLength={60}
          placeholder="Filter these"
          aria-label="Filter the list"
          className="h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
        />
      )}
      {matching.length === 0 ? (
        <p className="text-sm text-muted">Nothing matches “{filter.trim()}”.</p>
      ) : (
        <ul className="divide-y divide-border rounded-lg border border-border">
          {matching.slice(0, shown).map((o) => (
            <Row
              key={`${o.type}:${o.id}`}
              title={o.title}
              note={o.note}
              image={o.image}
              label={target ? "Choose" : "Add"}
              onClick={() => onPick(optionItem(o))}
            />
          ))}
        </ul>
      )}
      {matching.length > shown && (
        <ShowMore
          label={`Show more (${matching.length - shown})`}
          onClick={() => setShown((n) => n + PageSize)}
        />
      )}
    </div>
  );
}

function CustomForm({ onAdd }: { onAdd: (item: BuilderItem) => void }) {
  const [title, setTitle] = useState("");
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        if (!title.trim()) return;
        onAdd(placeholder("custom", title.trim().slice(0, 120)));
        setTitle("");
      }}
      className="space-y-2"
    >
      <label className="block text-sm font-medium" htmlFor="custom-title">
        What is it?
      </label>
      <input
        id="custom-title"
        value={title}
        onChange={(e) => setTitle(e.target.value)}
        maxLength={120}
        placeholder="e.g. Pick up cake, Drive to the lake"
        className="h-11 w-full rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
      />
      <button
        type="submit"
        className="h-11 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg disabled:opacity-60"
        disabled={!title.trim()}
      >
        Add to plan
      </button>
    </form>
  );
}
