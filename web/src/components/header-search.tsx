"use client";

import { useRouter } from "next/navigation";
import { useEffect, useId, useRef, useState } from "react";
import { rememberSearch } from "@/app/actions/searches";
import { CompassIcon, SearchIcon, UtensilsIcon } from "./icons";
import { OccasionIcon } from "./occasion-icon";

type Target = "movies" | "restaurants" | "activities" | "trips";

const targets: { key: Target; label: string; Icon: (p: { className?: string }) => React.ReactNode }[] = [
  { key: "movies", label: "Movies & shows", Icon: ({ className }) => <OccasionIcon code="movie-night" className={className} /> },
  { key: "restaurants", label: "Restaurants", Icon: UtensilsIcon },
  { key: "activities", label: "Activities", Icon: CompassIcon },
  { key: "trips", label: "Trips", Icon: ({ className }) => <OccasionIcon code="vacation" className={className} /> },
];

/** What the empty box cycles through, so people see it searches more than titles. */
const hints = ["movies", "restaurants", "activities", "cafés", "series", "parks"];

const foodWords =
  /\b(food|restaurants?|cafe|café|coffee|tea|bakery|biryani|pizza|burger|dosa|idli|thali|sushi|ramen|noodles?|chinese|italian|mexican|thai|korean food|south indian|north indian|andhra|chettinad|kerala|punjabi|mughlai|street food|dessert|ice cream|brunch|breakfast|lunch|dinner|buffet|bar|pub|brewery|dhaba|mess|veg|non-veg|kebab|shawarma|momos|seafood|barbecue|bbq)\b/i;
const activityWords =
  /\b(park|museum|gallery|bowling|karting|go[- ]?kart|trek|trekking|hike|hiking|trail|lake|zoo|spa|massage|yoga|gym|swimming|pool|sports?|cricket|football|badminton|tennis|escape room|arcade|gaming|board games?|paintball|trampoline|amusement|water park|theme park|workshop|class|pottery|painting|dance|concert|live music|comedy|karaoke|nightlife|club|lounge|shopping|mall|market|temple|fort|palace|planetarium|observatory|boating|cycling|picnic)\b/i;

const tripWords = /\b(trips?|getaways?|vacations?|holidays?|road trip|weekend away|hill stations?|resorts?|travel)\b/i;

/** The likeliest place for a search: trip words → trips (when offered), food words → restaurants, things to do → activities, anything else → movies. */
function guess(q: string, trips: boolean): Target {
  if (trips && tripWords.test(q)) return "trips";
  if (foodWords.test(q)) return "restaurants";
  if (activityWords.test(q)) return "activities";
  return "movies";
}

function hrefFor(target: Target, q: string): string {
  const query = encodeURIComponent(q);
  return target === "movies" ? `/browse?q=${query}` : `/${target}?q=${query}`; // trips: the page looks for a destination of that name
}

/**
 * The header search for everything: movies and series, restaurants and activities. While typing, a short menu offers
 * them, the likeliest first (Enter picks it). Movie searches are remembered for signed-in viewers (best effort).
 * `trips` adds destinations (flag V3.Trips).
 */
export function HeaderSearch({ trips = false }: { trips?: boolean }) {
  const router = useRouter();
  const listId = useId();
  const inputRef = useRef<HTMLInputElement>(null);
  const [q, setQ] = useState("");
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const [hint, setHint] = useState(0);

  // Rotate the hint every 2.5 s while the box is empty and idle.
  useEffect(() => {
    if (q || open) return;
    const timer = setInterval(() => setHint((h) => (h + 1) % hints.length), 2500);
    return () => clearInterval(timer);
  }, [q, open]);

  const query = q.trim();
  const offered = trips ? targets : targets.filter((t) => t.key !== "trips");
  const first = guess(query, trips);
  const options = [offered.find((t) => t.key === first)!, ...offered.filter((t) => t.key !== first)];
  const showMenu = open && query.length > 0;

  const go = (target: Target) => {
    if (!query) return;
    if (target === "movies") void rememberSearch("movie", query);
    setOpen(false);
    inputRef.current?.blur();
    router.push(hrefFor(target, query.slice(0, 60)));
  };

  return (
    <form
      role="search"
      onSubmit={(e) => {
        e.preventDefault();
        go(options[active]?.key ?? first);
      }}
      className="relative min-w-0 flex-1 md:w-44 md:flex-none md:transition-[width] md:focus-within:w-72 lg:w-64"
    >
      <SearchIcon className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-muted" />
      <input
        ref={inputRef}
        name="q"
        type="search"
        value={q}
        maxLength={100}
        autoComplete="off"
        role="combobox"
        aria-expanded={showMenu}
        aria-controls={listId}
        aria-activedescendant={showMenu ? `${listId}-${active}` : undefined}
        aria-label="Search movies, restaurants and activities"
        onChange={(e) => {
          setQ(e.target.value);
          setActive(0);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => setTimeout(() => setOpen(false), 150)}
        onKeyDown={(e) => {
          if (!showMenu) return;
          if (e.key === "ArrowDown" || e.key === "ArrowUp") {
            e.preventDefault();
            setActive((a) => (a + (e.key === "ArrowDown" ? 1 : options.length - 1)) % options.length);
          } else if (e.key === "Escape") {
            setOpen(false);
          }
        }}
        className="peer h-9 w-full rounded-full border border-border bg-surface pr-4 pl-9 text-sm outline-none focus:border-accent"
      />
      {/* The rotating hint, shown only while the box is empty (a real placeholder can't animate). */}
      {!q && (
        <span aria-hidden className="pointer-events-none absolute top-1/2 left-9 flex -translate-y-1/2 overflow-hidden text-sm whitespace-nowrap text-muted">
          Search&nbsp;
          <span key={hint} className="inline-block motion-safe:animate-[hint-in_350ms_ease-out]">
            {hints[hint]}
          </span>
          …
        </span>
      )}

      {showMenu && (
        <ul
          id={listId}
          role="listbox"
          aria-label="Search in"
          className="absolute top-full right-0 left-0 z-30 mt-1.5 overflow-hidden rounded-xl border border-border bg-bg py-1 shadow-lg"
        >
          {options.map((t, i) => (
            <li
              key={t.key}
              id={`${listId}-${i}`}
              role="option"
              aria-selected={i === active}
              onMouseDown={(e) => e.preventDefault()}
              onMouseEnter={() => setActive(i)}
              onClick={() => go(t.key)}
              className={`flex cursor-pointer items-center gap-2.5 px-3 py-2 text-sm ${i === active ? "bg-surface-2" : ""}`}
            >
              <t.Icon className="size-4 shrink-0 text-accent" />
              <span className="min-w-0 truncate">
                <span className="font-medium">{query}</span>
                <span className="text-muted"> in {t.label}</span>
              </span>
            </li>
          ))}
        </ul>
      )}
    </form>
  );
}
