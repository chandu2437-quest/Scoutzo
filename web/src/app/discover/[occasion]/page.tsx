import type { Metadata } from "next";
import { PlanItNow } from "@/components/plan-it-now";
import { ChooseCityButton } from "@/components/choose-city-button";
import { OccasionWorkspace, type WorkspaceFilm } from "@/components/occasion-workspace";
import { getFeatures } from "@/lib/api/context";
import { getNowShowing } from "@/lib/api/discovery";
import { workspaceSections } from "@/lib/workspaces";
import { getPlannableFor } from "@/lib/api/experiences";
import { LateHour, localDate, tomorrow, weekendDate } from "@/lib/plan-link";
import Image from "next/image";
import Link from "next/link";
import { notFound, redirect } from "next/navigation";
import { connection } from "next/server";
import { Suspense } from "react";
import {
  ExperienceCard,
  ExperienceGridSkeleton,
} from "@/components/experience-card";
import { AppliedLink, RemoveMark } from "@/components/applied-chip";
import { FilterMenu } from "@/components/filter-menu";
import { SectionTag } from "@/components/section-tag";
import { ShowMoreList } from "@/components/show-more-list";
import { OccasionIcon } from "@/components/occasion-icon";
import { TimeZoneSync } from "@/components/time-zone-sync";
import { TitleRow, TitleRowSkeleton } from "@/components/title-row";
import { searchCatalogItems } from "@/lib/api/catalog";
import { recommend } from "@/lib/api/discovery";
import { getExperienceTags, getOccasions } from "@/lib/api/experiences";
import { getReleaseCalendar } from "@/lib/api/releases";
import { formatShortDate } from "@/lib/format";
import { getViewerTime } from "@/lib/local-time";
import { getViewerLocation } from "@/lib/location";
import { experiencePhoto } from "@/lib/photos";
import { isoDate, nativeFirst, releaseToItem } from "@/lib/release-items";

type Props = PageProps<"/discover/[occasion]">;

export async function generateMetadata(props: Props): Promise<Metadata> {
  const { occasion } = await props.params;
  const found = (await getOccasions()).find((o) => o.code === occasion);
  return found
    ? { title: found.name, description: found.tagline }
    : { title: "Not found" };
}

export default function DiscoverPage(props: Props) {
  return (
    <Suspense fallback={<DiscoverSkeleton />}>
      <Discover params={props.params} searchParams={props.searchParams} />
    </Suspense>
  );
}

const settings = [
  { code: "atHome", name: "At home" },
  { code: "out", name: "Going out" },
] as const;

/** Budget chips: the most the viewer wants to spend, as a cost level (estimates, never prices). */
const budgets = [
  { code: "free", name: "Free" },
  { code: "low", name: "Low cost" },
  { code: "medium", name: "Up to mid-range" },
] as const;

/** Time chips: how long the viewer has, in minutes. */
const times = [
  { code: "60", name: "Up to 1 h" },
  { code: "120", name: "Up to 2 h" },
  { code: "180", name: "Up to 3 h" },
] as const;

type Chip = { code: string; name: string };

/** Vacation trip types, from duration: a long day out, or a getaway (multi-day ideas carry no hours). */
const trips = [
  { code: "day", name: "Day out" },
  { code: "getaway", name: "Getaway" },
] as const;

type Filter = "setting" | "goodFor" | "budget" | "time" | "trip";
type State = {
  setting?: string;
  goodFor?: string;
  budget?: string;
  time?: string;
  trip?: string;
  into?: string;
  group?: string;
};

/** A quick chip: one tap sets these values (a second tap clears them). */
type Quick = { label: string; set: Partial<State>; hint?: string };

/**
 * What each occasion offers (spec §4–5: occasion-specific quick chips, the rest in Filters, no irrelevant filters).
 * `fixed` values always apply; `defaults` apply until the viewer picks something else.
 */
type OccasionConfig = {
  headline: string;
  filters: Filter[];
  quick: Quick[];
  fixed?: { setting?: "atHome" | "out" };
  defaults?: { goodFor?: string };
  settingNames?: Record<string, string>;
  /** Weekend: "Day trips", "Weekend getaways" and "More activities" as collections after the top picks. */
  collections?: boolean;
  /** Surprise Me: one pick at a time, with "Try another". */
  single?: boolean;
  /** Heading for the main results (default "Top picks"). */
  picksHeading?: string;
  tag?: string;
};

const configs: Record<string, OccasionConfig> = {
  tonight: {
    headline: "Make tonight count",
    filters: ["setting", "goodFor", "budget", "time"],
    quick: [
      { label: "Going out", set: { setting: "out" } },
      { label: "At home", set: { setting: "atHome" } },
      { label: "Food", set: { into: "food" } },
      { label: "Up to 2 h", set: { time: "120" } },
    ],
  },
  weekend: {
    headline: "Make this weekend count",
    filters: ["setting", "goodFor", "budget", "time"],
    quick: [
      { label: "Food", set: { into: "food" } },
      { label: "Outdoors", set: { into: "outdoors" } },
      { label: "Activities", set: { into: "active" } },
      { label: "Culture", set: { into: "culture" } },
    ],
    collections: true,
  },
  "date-night": {
    headline: "Make date night special",
    filters: ["setting", "budget", "time"],
    // Moods are editorial groupings of our idea categories (shown in the hint), not provider data.
    quick: [
      {
        label: "Romantic",
        set: { into: "food,culture,music" },
        hint: "Food, culture and music ideas",
      },
      {
        label: "Casual",
        set: { into: "snacks,games,movies,social" },
        hint: "Street food, games, movies and social ideas",
      },
      {
        label: "Adventure",
        set: { into: "active,outdoors" },
        hint: "Active and outdoor ideas",
      },
    ],
    defaults: { goodFor: "couple" },
    tag: "For two",
  },
  "stay-in": {
    headline: "Make staying in fun",
    filters: ["goodFor", "budget", "time"],
    quick: [
      { label: "Movies", set: { into: "movies" } },
      { label: "Cooking", set: { into: "food" } },
      { label: "Games", set: { into: "games" } },
      { label: "Relaxation", set: { into: "wellness" } },
    ],
    fixed: { setting: "atHome" },
    tag: "No location needed",
  },
  vacation: {
    headline: "Plan your next getaway",
    filters: ["goodFor", "budget", "trip"],
    quick: [
      { label: "Day out", set: { trip: "day" } },
      { label: "Getaway", set: { trip: "getaway" } },
      { label: "Low cost", set: { budget: "low" } },
    ],
    picksHeading: "Destinations",
  },
  "movie-night": {
    headline: "Pick tonight's movie",
    filters: ["setting", "goodFor", "time"],
    quick: [
      { label: "Streaming", set: { setting: "atHome" }, hint: "Watch at home" },
      { label: "Theatre", set: { setting: "out" }, hint: "Go to the cinema" },
    ],
    settingNames: { atHome: "At home", out: "Cinema" },
  },
  "surprise-me": {
    headline: "Let us surprise you",
    filters: ["setting", "goodFor", "budget", "time"],
    quick: [],
    single: true,
  },
};
const defaultConfig: OccasionConfig = {
  headline: "Ideas for you",
  filters: ["setting", "goodFor", "budget", "time"],
  quick: [],
};

/** Top picks shown first (4 per row on desktop, 2 on phones). */
const topCount = 4;
/** More ideas shown before "Show more". */
const initialCount = 8;

function one(value: string | string[] | undefined): string | undefined {
  return typeof value === "string" && value ? value : undefined;
}

async function Discover({
  params,
  searchParams,
}: Pick<Props, "params" | "searchParams">) {
  const [{ occasion: code }, query, location] = await Promise.all([
    params,
    searchParams,
    getViewerLocation(),
  ]);
  const [occasions, tags, time] = await Promise.all([
    getOccasions(),
    getExperienceTags(),
    getViewerTime(location.country),
  ]);
  const occasion = occasions.find((o) => o.code === code);
  if (!occasion) notFound();
  const plannable = await getPlannableFor(occasion.code, location.country);

  const features = await getFeatures();
  // Vacation is trip discovery once it is on (flag V3.Trips): destinations for your days and budget, not an idea grid.
  if (occasion.code === "vacation" && features.trips) redirect("/trips");
  const sections = features.workspaces ? workspaceSections[occasion.code] : undefined;
  if (sections) {
    return (
      <Workspace
        occasion={occasion}
        occasions={occasions}
        sections={sections}
        headline={(configs[occasion.code] ?? defaultConfig).headline}
        location={location}
        timeZone={time.timeZone}
        browserZone={time.browserZone}
      />
    );
  }

  const config = configs[occasion.code] ?? defaultConfig;
  const offers = (f: Filter) => config.filters.includes(f);
  // Only known values reach the API; anything else is ignored rather than shown as an error.
  const setting =
    offers("setting") || config.quick.some((q) => q.set.setting)
      ? settings.find((s) => s.code === one(query.setting))?.code
      : undefined;
  const goodFor = offers("goodFor")
    ? tags.goodFor.find((g) => g.code === one(query.goodFor))?.code
    : undefined;
  const trip = offers("trip")
    ? trips.find((x) => x.code === one(query.trip))?.code
    : undefined;
  const group = groups.find((g) => g.code === one(query.group))?.code;
  const pick = Math.max(0, Number.parseInt(one(query.pick) ?? "0", 10) || 0);
  const settingChips = settings.map((s) => ({
    code: s.code,
    name: config.settingNames?.[s.code] ?? s.name,
  }));
  const budget = budgets.find((b) => b.code === one(query.budget))?.code;
  const minutes = times.find((m) => m.code === one(query.time))?.code;
  const requested = (one(query.into) ?? one(query.category) ?? "").split(",");
  const into = tags.categories
    .filter((c) => requested.includes(c.code))
    .map((c) => c.code);

  const result = await recommend({
    occasion: occasion.code,
    country: location.country,
    timeZone: time.browserZone,
    setting: config.fixed?.setting ?? setting ?? null,
    goodFor: goodFor ?? config.defaults?.goodFor ?? null,
    maxCost: budget ?? null,
    maxMinutes: minutes ? Number(minutes) : null,
    interests: into.length > 0 ? into : null,
    limit: 24,
  });

  const state: State = {
    setting,
    goodFor,
    budget,
    time: minutes,
    trip,
    into: into.join(",") || undefined,
    group,
  };
  // Interests rank ideas in the recommender; a picked interest also narrows the list to ideas in it. Trip type is about
  // length, which the recommender doesn't filter on. Both apply here, on the returned ideas.
  const ideas = (result?.results ?? []).filter(
    (r) =>
      (into.length === 0 ||
        into.some((c) => r.experience.categories.includes(c))) &&
      (!trip ||
        (trip === "getaway"
          ? r.experience.durationMinutes === null ||
            r.experience.categories.includes("travel")
          : r.experience.durationMinutes !== null)),
  );
  const href = (next: State) => {
    const q = new URLSearchParams();
    for (const [k, v] of Object.entries(next)) if (v) q.set(k, v);
    const qs = q.toString();
    return `/discover/${occasion.code}${qs ? `?${qs}` : ""}`;
  };
  const hrefWith = (key: keyof State, value: string | undefined) =>
    href({ ...state, group: undefined, [key]: value });
  const quickOn = (q: Quick) =>
    Object.entries(q.set).every(([k, v]) => state[k as keyof State] === v);
  const quickHref = (q: Quick) => {
    const on = quickOn(q);
    const next: State = { ...state, group: undefined };
    for (const [k, v] of Object.entries(q.set))
      next[k as keyof State] = on ? undefined : v;
    return href(next);
  };
  const inQuick = (key: keyof State, value: string | undefined) =>
    config.quick.some((q) => quickOn(q) && q.set[key] === value);
  const applied = [
    {
      key: "setting" as const,
      value: setting,
      label: settingChips.find((s) => s.code === setting)?.name,
    },
    {
      key: "goodFor" as const,
      value: goodFor,
      label: tags.goodFor.find((g) => g.code === goodFor)?.name,
    },
    {
      key: "budget" as const,
      value: budget,
      label: budgets.find((b) => b.code === budget)?.name,
    },
    {
      key: "time" as const,
      value: minutes,
      label: times.find((m) => m.code === minutes)?.name,
    },
    {
      key: "trip" as const,
      value: trip,
      label: trips.find((x) => x.code === trip)?.name,
    },
  ]
    .filter((a) => a.value && a.label && !inQuick(a.key, a.value))
    .map((a): { key: string; label: string; href: string } => ({
      key: a.key,
      label: a.label!,
      href: hrefWith(a.key, undefined),
    }))
    .concat(
      // Interests picked one by one in Filters (a quick chip that covers them already shows ×).
      config.quick.some((q) => quickOn(q) && q.set.into)
        ? []
        : into.map((c) => ({
            key: `into-${c}`,
            label: tags.categories.find((x) => x.code === c)?.name ?? c,
            href: hrefWith(
              "into",
              into.filter((x) => x !== c).join(",") || undefined,
            ),
          })),
    );
  const anyFilter = [setting, goodFor, budget, minutes, trip, state.into].some(
    Boolean,
  );
  const single =
    (key: keyof State, current: string | undefined) => (c: string) =>
      hrefWith(key, c === current ? undefined : c);
  const forYouOn = !anyFilter;
  const filterCount =
    [setting, goodFor, budget, minutes, trip].filter(Boolean).length +
    (config.quick.some(quickOn) ? 0 : into.length > 0 ? 1 : 0);
  const chip = (on: boolean) =>
    `inline-flex h-9 shrink-0 items-center gap-1 rounded-full border px-3.5 text-[13px] whitespace-nowrap transition ${on ? "border-accent bg-accent text-accent-fg" : "border-border bg-surface hover:border-accent hover:text-accent"}`;

  const picks = ideas.slice(0, topCount);
  const rest = ideas.slice(topCount);
  const grouped = config.collections ? collectionsOf(ideas, rest) : [];
  const shownGroup = grouped.find((g) => g.code === group);

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <TimeZoneSync current={time.browserZone} />
      {/* Occasion tabs (spec figure): switch occasion in one tap; the current one is highlighted. */}
      <nav
        aria-label="Occasions"
        className="-mx-4 flex items-center gap-1 overflow-x-auto border-b border-border px-4 [scrollbar-width:none] sm:-mx-6 sm:px-6"
      >
        {occasions.map((o) => (
          <Link
            key={o.code}
            href={`/discover/${o.code}`}
            aria-current={o.code === occasion.code ? "page" : undefined}
            className={`-mb-px inline-flex h-11 shrink-0 items-center gap-1.5 border-b-2 px-3 text-sm whitespace-nowrap transition ${
              o.code === occasion.code
                ? "border-accent font-semibold text-fg"
                : "border-transparent text-muted hover:text-fg"
            }`}
          >
            <OccasionIcon code={o.code} className="size-4" />
            {o.name}
          </Link>
        ))}
      </nav>

      <header className="flex items-center gap-2">
        <h1 className="text-gradient w-fit text-2xl font-bold tracking-tight sm:text-3xl">
          {config.headline}
        </h1>
        {config.tag && <SectionTag>{config.tag}</SectionTag>}
        {/* The small print (what was assumed, where places come from) stays one tap away. */}
        {result && (
          <details className="group relative">
            <summary
              aria-label="How these ideas are picked"
              className="grid size-9 cursor-pointer list-none place-items-center rounded-full border border-border text-xs text-muted hover:border-accent hover:text-accent [&::-webkit-details-marker]:hidden"
            >
              i
            </summary>
            <ul className="absolute top-full left-0 z-20 mt-1.5 w-[min(20rem,calc(100vw-2rem))] space-y-1 rounded-xl border border-border bg-bg p-3 text-xs text-muted shadow-lg">
              <li className="font-medium text-fg">{occasion.tagline}</li>
              {result.assumptions.map((a) => (
                <li key={a}>{a}</li>
              ))}
              <li>{result.places.note}</li>
            </ul>
          </details>
        )}
      </header>

      {/* Quick chips (For you + this occasion's few) and Filters for the rest (spec: 5–6 quick chips and a drawer). */}
      {
        <section
          aria-label="Refine"
          className="-mx-4 flex items-center gap-1.5 overflow-x-auto px-4 pb-0.5 [scrollbar-width:none] sm:-mx-6 sm:px-6"
        >
          <Link
            href={`/discover/${occasion.code}`}
            scroll={false}
            aria-pressed={forYouOn}
            className={chip(forYouOn)}
          >
            For you
          </Link>
          {/* Anything set from the Filters menu (and not already a quick chip above), each removable here. */}
          {applied.map((a) => (
            <AppliedLink key={a.key} href={a.href} label={a.label} />
          ))}
          {config.quick.map((q) => (
            <Link
              key={q.label}
              href={quickHref(q)}
              scroll={false}
              aria-pressed={quickOn(q)}
              title={q.hint}
              className={chip(quickOn(q))}
            >
              {q.label}
              {quickOn(q) && <RemoveMark />}
            </Link>
          ))}
          <FilterMenu active={filterCount} align="left">
            <div className="w-full space-y-2.5">
              {offers("setting") && (
                <ChipGroup
                  label="Where"
                  values={settingChips}
                  isOn={(c) => c === setting}
                  href={single("setting", setting)}
                />
              )}
              {offers("goodFor") && (
                <ChipGroup
                  label="With"
                  values={tags.goodFor}
                  isOn={(c) => c === goodFor}
                  href={single("goodFor", goodFor)}
                />
              )}
              {offers("budget") && (
                <ChipGroup
                  label={
                    config.defaults?.goodFor === "couple"
                      ? "Budget for two"
                      : "Budget"
                  }
                  values={budgets}
                  isOn={(c) => c === budget}
                  href={single("budget", budget)}
                />
              )}
              {offers("trip") && (
                <ChipGroup
                  label="Trip"
                  values={trips}
                  isOn={(c) => c === trip}
                  href={single("trip", trip)}
                />
              )}
              {offers("time") && (
                <ChipGroup
                  label="Time"
                  values={times}
                  isOn={(c) => c === minutes}
                  href={single("time", minutes)}
                />
              )}
              <ChipGroup
                label="Into"
                values={tags.categories}
                isOn={(c) => into.includes(c)}
                href={(c) =>
                  hrefWith(
                    "into",
                    (into.includes(c)
                      ? into.filter((x) => x !== c)
                      : [...into, c]
                    ).join(",") || undefined,
                  )
                }
              />
              {anyFilter && (
                <Link
                  href={`/discover/${occasion.code}`}
                  scroll={false}
                  className="block text-xs text-accent hover:underline"
                >
                  Clear all
                </Link>
              )}
            </div>
          </FilterMenu>
        </section>
      }

      {/* One-tap real plans (experience engine) where the viewer has a city; the editorial ideas follow. */}
      {location.city && !anyFilter && (
        <PlanItNow
          ideas={plannable}
          occasion={occasion.code}
          date={
            occasion.code === "weekend"
              ? weekendDate(time.timeZone, time.weekday)
              : localDate(time.timeZone, time.hour >= LateHour ? tomorrow() : undefined)
          }
          note={
            occasion.code === "weekend"
              ? "For this weekend: real places that are open, with travel times."
              : time.hour >= LateHour
                ? "It's late, so these are for tomorrow: real places that are open, with travel times."
                : undefined
          }
        />
      )}

      {!result ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">
            Ideas couldn&apos;t be loaded right now.
          </p>
          <p className="mt-1 text-sm text-muted">
            Please try again in a moment.
          </p>
        </div>
      ) : ideas.length === 0 ? (
        <div className="rounded-xl border border-border bg-surface p-10 text-center">
          <p className="font-medium">No ideas match all of those.</p>
          {anyFilter && (
            <Link
              href={`/discover/${occasion.code}`}
              className="mt-2 inline-block text-sm text-accent hover:underline"
            >
              Clear the filters
            </Link>
          )}
        </div>
      ) : config.single ? (
        <SurprisePick
          ideas={ideas}
          pick={pick}
          occasion={occasion.code}
          hrefFor={(n) => {
            const url = href(state);
            return `${url}${url.includes("?") ? "&" : "?"}pick=${n}`;
          }}
        />
      ) : shownGroup ? (
        <section aria-labelledby="group" className="space-y-2">
          <div className="flex items-center justify-between gap-3">
            <h2 id="group" className="text-lg font-semibold tracking-tight">
              {shownGroup.name}{" "}
              <span className="text-sm font-normal text-muted">
                {shownGroup.ideas.length}
              </span>
            </h2>
            <Link
              href={href({ ...state, group: undefined })}
              scroll={false}
              className="text-sm text-muted hover:text-accent"
            >
              ← All ideas
            </Link>
          </div>
          <IdeaGrid ideas={shownGroup.ideas} occasion={occasion.code} />
        </section>
      ) : (
        <>
          <section aria-labelledby="top-picks" className="space-y-2">
            <h2 id="top-picks" className="text-lg font-semibold tracking-tight">
              {config.picksHeading ?? "Top picks"}
            </h2>
            <ul className="grid grid-cols-2 gap-3 sm:gap-4 lg:grid-cols-4">
              {picks.map((r) => (
                <li key={r.experience.id}>
                  <ExperienceCard
                    compact
                    experience={r.experience}
                    occasion={occasion.code}
                    saved={r.isSaved}
                  />
                </li>
              ))}
            </ul>
          </section>
          {grouped.length > 0 ? (
            <section aria-labelledby="collections" className="space-y-2">
              <h2
                id="collections"
                className="text-lg font-semibold tracking-tight"
              >
                More to explore
              </h2>
              <ul className="grid grid-cols-1 gap-3 sm:grid-cols-3 sm:gap-4">
                {grouped.map((g) => (
                  <li key={g.code}>
                    <CollectionTile
                      name={g.name}
                      count={g.ideas.length}
                      photo={g.photo}
                      href={href({ ...state, group: g.code })}
                    />
                  </li>
                ))}
              </ul>
            </section>
          ) : (
            rest.length > 0 && (
              <section aria-labelledby="more-ideas" className="space-y-2">
                <h2
                  id="more-ideas"
                  className="text-lg font-semibold tracking-tight"
                >
                  More ideas
                </h2>
                <IdeaGrid ideas={rest} occasion={occasion.code} />
              </section>
            )
          )}
          {result.excludedCount > 0 && (
            <p className="text-sm text-muted">
              {result.excludedCount} more{" "}
              {result.excludedCount === 1 ? "idea doesn't" : "ideas don't"} fit
              your filters.{" "}
              <Link
                href={`/discover/${occasion.code}`}
                className="text-accent hover:underline"
              >
                Clear the filters
              </Link>
            </p>
          )}
        </>
      )}

      {occasion.code === "movie-night" && (
        <Suspense fallback={<TitleRowSkeleton rows={2} />}>
          <MovieRows />
        </Suspense>
      )}
    </div>
  );
}

type Recommendation = NonNullable<
  Awaited<ReturnType<typeof recommend>>
>["results"][number];

function IdeaGrid({
  ideas,
  occasion,
}: {
  ideas: Recommendation[];
  occasion: string;
}) {
  return (
    <ShowMoreList
      initial={initialCount}
      className="grid grid-cols-2 gap-3 sm:gap-4 lg:grid-cols-4"
    >
      {ideas.map((r) => (
        <li key={r.experience.id}>
          <ExperienceCard
            compact
            experience={r.experience}
            occasion={occasion}
            saved={r.isSaved}
          />
        </li>
      ))}
    </ShowMoreList>
  );
}

/** Weekend collections (spec figure: Day trips, Weekend getaways, More activities), by editorial duration estimates. */
const groups = [
  { code: "day", name: "Day trips" },
  { code: "getaway", name: "Weekend getaways" },
  { code: "more", name: "More activities" },
] as const;

function collectionsOf(all: Recommendation[], rest: Recommendation[]) {
  const pick = {
    day: all.filter(
      (r) =>
        r.experience.durationMinutes !== null &&
        r.experience.durationMinutes > 180,
    ),
    getaway: all.filter((r) => r.experience.durationMinutes === null),
    more: rest.filter(
      (r) =>
        r.experience.durationMinutes !== null &&
        r.experience.durationMinutes <= 180,
    ),
  };
  return groups
    .map((g) => ({
      ...g,
      ideas: pick[g.code],
      photo:
        pick[g.code]
          .map((r) => experiencePhoto(r.experience)?.src)
          .find(Boolean) ?? null,
    }))
    .filter((g) => g.ideas.length > 0);
}

function CollectionTile({
  name,
  count,
  photo,
  href,
}: {
  name: string;
  count: number;
  photo: string | null;
  href: string;
}) {
  return (
    <Link
      href={href}
      scroll={false}
      className="group relative flex h-28 items-end overflow-hidden rounded-xl bg-surface-2 p-3 sm:h-32"
    >
      {photo && (
        <Image
          src={photo}
          alt=""
          fill
          sizes="(min-width: 640px) 33vw, 100vw"
          className="object-cover transition-transform duration-300 group-hover:scale-[1.03] motion-reduce:transition-none"
        />
      )}
      <span
        className="absolute inset-0 bg-gradient-to-t from-black/75 via-black/25 to-transparent"
        aria-hidden
      />
      <span className="relative text-white">
        <span className="block text-base font-semibold">{name} →</span>
        <span className="block text-xs text-white/85">
          {count} {count === 1 ? "idea" : "ideas"}
        </span>
      </span>
    </Link>
  );
}

/** Surprise Me: one idea at a time (best match first), with why, and "Try another" that never repeats the last one. */
function SurprisePick({
  ideas,
  pick,
  occasion,
  hrefFor,
}: {
  ideas: Recommendation[];
  pick: number;
  occasion: string;
  hrefFor: (n: number) => string;
}) {
  const index = pick % ideas.length;
  const r = ideas[index];
  return (
    <section
      aria-label="Your surprise"
      className="mx-auto w-full max-w-xl space-y-3"
    >
      <ExperienceCard
        experience={r.experience}
        occasion={occasion}
        reasons={r.matchReasons}
        saved={r.isSaved}
      />
      <div className="flex flex-wrap items-center justify-center gap-2">
        <Link
          href={`/experiences/${r.experience.id}?from=${occasion}`}
          className="inline-flex h-11 items-center rounded-lg bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90"
        >
          Plan this
        </Link>
        {ideas.length > 1 && (
          <Link
            href={hrefFor(index + 1)}
            scroll={false}
            className="inline-flex h-11 items-center rounded-lg border border-border bg-surface px-5 text-sm font-medium hover:border-accent hover:text-accent"
          >
            Try another
          </Link>
        )}
      </div>
      <p className="text-center text-xs text-muted">
        Idea {index + 1} of {ideas.length}
      </p>
    </section>
  );
}

function ChipGroup({
  label,
  values,
  isOn,
  href,
}: {
  label: string;
  values: readonly Chip[];
  isOn: (code: string) => boolean;
  href: (code: string) => string;
}) {
  return (
    <div className="flex flex-wrap items-center gap-1.5">
      <span className="w-full text-[11px] font-medium uppercase tracking-wide text-muted">
        {label}
      </span>
      {values.map((v) => {
        const on = isOn(v.code);
        return (
          <Link
            key={v.code}
            href={href(v.code)}
            aria-pressed={on}
            scroll={false}
            className={`inline-flex h-9 items-center gap-1 rounded-full border px-3.5 text-[13px] transition ${
              on
                ? "border-accent bg-accent text-accent-fg"
                : "border-border bg-surface hover:border-accent hover:text-accent"
            }`}
          >
            {v.name}
            {on && <RemoveMark />}
          </Link>
        );
      })}
    </div>
  );
}

/** Movie night: real titles to pick from, in theatres (per-country release dates) and popular in the viewer's language. */
async function MovieRows() {
  await connection();
  const location = await getViewerLocation();
  const { country, language } = location;
  const [nowPlaying, popular] = await Promise.all([
    getReleaseCalendar({
      country,
      channel: "theatrical",
      from: isoDate(-42),
      to: isoDate(),
      order: "desc",
      pageSize: 60,
    }),
    searchCatalogItems({
      language,
      releasedTo: isoDate(),
      sort: "popularity",
      pageSize: 16,
    }),
  ]);
  const now = nativeFirst(
    language,
    nowPlaying.items.map((e) =>
      releaseToItem(e, formatShortDate(e.releaseDate)),
    ),
  ).slice(0, 16);
  const picks = popular.ok ? popular.data.items : [];

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      {now.length > 0 && (
        <TitleRow
          title="Recent cinema releases"
          tag="Last 6 weeks"
          hint="Released in cinemas in the last six weeks; check the cinema's own site for showtimes"
          href={`/releases?country=${country}&when=now`}
          items={now}
        />
      )}
      {picks.length > 0 && (
        <TitleRow
          title={`Popular in ${location.languageName}`}
          tag="Popular"
          hint="Open a title to see where it's streaming in your country"
          href={`/browse?language=${language}`}
          items={picks}
        />
      )}
    </div>
  );
}

function DiscoverSkeleton() {
  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <div className="h-8 animate-pulse rounded-full bg-surface" />
      <ExperienceGridSkeleton />
    </div>
  );
}

type Occasions = Awaited<ReturnType<typeof getOccasions>>;
type ViewerLocation = Awaited<ReturnType<typeof getViewerLocation>>;

/**
 * V3 occasion workspace (flag V3.Workspaces): one tap from Home to real results. The occasion's sections (films,
 * cinemas, food, things to do) come first and react to each other; the editorial ideas follow as "More ideas".
 */
async function Workspace({
  occasion,
  occasions,
  sections,
  headline,
  location,
  timeZone,
  browserZone,
}: {
  occasion: Occasions[number];
  occasions: Occasions;
  sections: (typeof workspaceSections)[string];
  headline: string;
  location: ViewerLocation;
  timeZone: string;
  browserZone: string | null;
}) {
  const needsFilms = (id: string) => sections.some((s) => s.kind === "films" && s.id === id);
  const [showing, releases, popular, ideas] = await Promise.all([
    needsFilms("now") ? getNowShowing(location.country, location.city) : null,
    needsFilms("now")
      ? getReleaseCalendar({ country: location.country, channel: "theatrical", from: isoDate(-42), to: isoDate(), order: "desc", pageSize: 40 })
      : null,
    needsFilms("stream")
      ? searchCatalogItems({ language: location.language, releasedTo: isoDate(), sort: "popularity", pageSize: 24 })
      : null,
    recommend({
      occasion: occasion.code,
      country: location.country,
      timeZone: browserZone,
      setting: occasion.code === "stay-in" ? "atHome" : null,
      goodFor: occasion.code === "date-night" ? "couple" : null,
      maxCost: null,
      maxMinutes: null,
      interests: null,
      limit: 24,
    }),
  ]);
  // In cinemas: what the showtimes provider lists near the city; otherwise recent cinema releases, labelled as such.
  const now: WorkspaceFilm[] = showing?.titles.length
    ? showing.titles.map((t) => ({ id: t.id, title: t.title, posterPath: t.posterPath, note: null }))
    : (releases?.items ?? []).map((e) => ({ id: e.itemId, title: e.title, posterPath: e.posterPath, note: `Released ${formatShortDate(e.releaseDate)}` }));
  const stream: WorkspaceFilm[] = popular?.ok
    ? popular.data.items.map((t) => ({ id: t.id, title: t.title, posterPath: t.posterPath, note: t.releaseYear ? String(t.releaseYear) : null }))
    : [];
  const films = { now: dedupe(now), stream: dedupe(stream) };
  const nowSection = sections.find((s) => s.id === "now");
  const shownSections = sections.map((s) =>
    s === nowSection && !showing?.titles.length ? { ...s, title: "Recent cinema releases", hint: "No showtimes here: check the cinema" } : s,
  );
  const city = location.city;

  return (
    <div className="flex flex-col gap-4 sm:gap-6">
      <TimeZoneSync current={browserZone} />
      <nav
        aria-label="Occasions"
        className="-mx-4 flex items-center gap-1 overflow-x-auto border-b border-border px-4 [scrollbar-width:none] sm:-mx-6 sm:px-6"
      >
        {occasions.map((o) => (
          <Link
            key={o.code}
            href={`/discover/${o.code}`}
            aria-current={o.code === occasion.code ? "page" : undefined}
            className={`-mb-px inline-flex h-11 shrink-0 items-center gap-1.5 border-b-2 px-3 text-sm whitespace-nowrap transition ${
              o.code === occasion.code ? "border-accent font-semibold text-fg" : "border-transparent text-muted hover:text-fg"
            }`}
          >
            <OccasionIcon code={o.code} className="size-4" />
            {o.name}
          </Link>
        ))}
      </nav>
      <h1 className="text-gradient w-fit text-2xl font-bold tracking-tight sm:text-3xl">{headline}</h1>

      {city ? (
        <OccasionWorkspace
          occasion={occasion.code}
          planName={occasion.name}
          sections={shownSections}
          films={films}
          city={city}
          country={location.country}
          unit={location.country === "US" ? "miles" : "km"}
          date={localDate(timeZone)}
          note={showing?.attribution ?? undefined}
        />
      ) : (
        <div className="rounded-xl border border-border bg-surface p-6 text-center">
          <p className="font-medium">Choose your city to see places near you.</p>
          <div className="mt-3 flex justify-center">
            <ChooseCityButton />
          </div>
        </div>
      )}

      {(ideas?.results.length ?? 0) > 0 && (
        <section aria-labelledby="more-ideas" className="space-y-2">
          <h2 id="more-ideas" className="text-lg font-semibold tracking-tight">
            More ideas
          </h2>
          <IdeaGrid ideas={ideas!.results} occasion={occasion.code} />
        </section>
      )}
    </div>
  );
}

function dedupe(films: WorkspaceFilm[]): WorkspaceFilm[] {
  const seen = new Set<string>();
  return films.filter((f) => !seen.has(f.id) && seen.add(f.id));
}
