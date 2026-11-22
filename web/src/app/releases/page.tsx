import type { Metadata } from "next";
import Link from "next/link";
import { SectionTag } from "@/components/section-tag";
import { ShowMoreList } from "@/components/show-more-list";
import { connection } from "next/server";
import { Suspense } from "react";
import { CountryPicker } from "@/components/country-picker";
import { ItemCard } from "@/components/item-card";
import { getReleaseCalendar, type ReleaseCalendarEntry } from "@/lib/api/releases";
import { formatShortDate } from "@/lib/format";
import { languageName } from "@/lib/languages";
import { getViewerLocation } from "@/lib/location";

export const metadata: Metadata = { title: "Release calendar" };

const windows = {
  now: { fromDays: -42, toDays: 0, order: "desc" as const },
  upcoming: { fromDays: 1, toDays: 90, order: "asc" as const },
};
type When = keyof typeof windows;

/** Cinema releases or digital (OTT) releases: one channel per page, never mixed. */
const channels = {
  // "Recent cinema releases", not "Now playing": we know release dates, not current showtimes.
  theatrical: { now: "Recent cinema releases", upcoming: "Coming to cinemas", noun: "Cinema", empty: "cinema releases" },
  ott: { now: "New on streaming", upcoming: "Coming to streaming", noun: "Digital (streaming)", empty: "streaming releases" },
};
type Channel = keyof typeof channels;

export default function ReleasesPage(props: PageProps<"/releases">) {
  return (
    <div className="space-y-6">
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" aria-label="Loading releases" />}>
        <Releases searchParams={props.searchParams} />
      </Suspense>
    </div>
  );
}

function isoDate(offsetDays: number): string {
  const date = new Date();
  date.setUTCDate(date.getUTCDate() + offsetDays);
  return date.toISOString().slice(0, 10);
}

function first(value: string | string[] | undefined) {
  return Array.isArray(value) ? value[0] : value;
}

async function Releases({ searchParams }: Pick<PageProps<"/releases">, "searchParams">) {
  // Read the request first: the page depends on today's date and the viewer's location.
  const params = await searchParams;
  await connection();
  const location = await getViewerLocation();
  const market = location.markets.find((m) => m.country === first(params.country)?.toUpperCase()) ?? location.markets.find((m) => m.country === location.country)!;
  const when: When = first(params.when) === "upcoming" ? "upcoming" : "now";
  const languageParam = first(params.language);
  const language = languageParam && market.languages.includes(languageParam) ? languageParam : undefined;
  const window = windows[when];
  const channel: Channel = first(params.channel) === "ott" ? "ott" : "theatrical";
  const labels = channels[channel];

  const data = await getReleaseCalendar({
    country: market.country,
    channel,
    from: isoDate(window.fromDays),
    to: isoDate(window.toDays),
    order: window.order,
    language,
    pageSize: 100,
  });

  // Grouped by week (in calendar order); within a week the viewer's language comes first.
  const native = location.language;
  const items = data.items;
  const weeks = groupByWeek(items, isoDate(0)).map((w) => ({
    ...w,
    entries: [...w.entries.filter((e) => e.originalLanguage === native), ...w.entries.filter((e) => e.originalLanguage !== native)],
  }));
  // About 24 titles first (whole weeks), the rest behind "Show more".
  let shownWeeks = 0;
  for (let count = 0; shownWeeks < weeks.length && count < 24; shownWeeks++) count += weeks[shownWeeks].entries.length;
  const href = (next: { country?: string; when?: When; language?: string | null; channel?: Channel }) => {
    const q = new URLSearchParams({ country: next.country ?? market.country, when: next.when ?? when });
    if ((next.channel ?? channel) === "ott") q.set("channel", "ott");
    const lang = next.language === null ? undefined : (next.language ?? language);
    if (lang) q.set("language", lang);
    return `/releases?${q}`;
  };

  return (
    <>
      <header className="space-y-2">
        <div className="flex items-center justify-between gap-3">
          <div className="flex min-w-0 items-center gap-2">
            <h1 className="truncate text-xl font-semibold tracking-tight sm:text-2xl">
              {labels[when]}
              {language ? ` · ${languageName(language)}` : ""}
            </h1>
            {/* One tag instead of a paragraph; the details are its tooltip. */}
            <SectionTag
              hint={`${labels.noun} release dates from TMDB for ${market.name}.${channel === "ott" ? " Which service a title is on is shown on the title's page." : " A release date doesn't mean it's still showing; check the cinema."}`}
            >
              {when === "upcoming" ? "Dates may change" : `Last ${-window.fromDays} days`}
            </SectionTag>
          </div>
          <p className="shrink-0 text-sm text-muted">
            {data.totalCount}
            <span className="hidden sm:inline"> {data.totalCount === 1 ? "movie" : "movies"}</span>
          </p>
        </div>
        {/* All the choices on one line, scrolling sideways on phones. */}
        <div className="-mx-4 flex items-center gap-3 overflow-x-auto px-4 pb-0.5 [scrollbar-width:none] sm:-mx-6 sm:px-6">
          <nav aria-label="Where" className="flex shrink-0 gap-1">
            {(Object.keys(channels) as Channel[]).map((c) => (
              <Link
                key={c}
                href={href({ channel: c })}
                aria-current={c === channel ? "page" : undefined}
                className={`inline-flex h-9 items-center whitespace-nowrap rounded-full px-3 text-sm ${c === channel ? "bg-surface-2 font-medium text-fg" : "text-muted hover:text-fg"}`}
              >
                {c === "ott" ? "Streaming" : "Theatres"}
              </Link>
            ))}
          </nav>
          <nav aria-label="When" className="flex shrink-0 gap-1">
            {(Object.keys(windows) as When[]).map((w) => (
              <Link
                key={w}
                href={href({ when: w })}
                aria-current={w === when ? "page" : undefined}
                className={`inline-flex h-9 items-center whitespace-nowrap rounded-full px-3 text-sm ${w === when ? "bg-surface-2 font-medium text-fg" : "text-muted hover:text-fg"}`}
              >
                {w === "now" ? "Recent" : "Coming soon"}
              </Link>
            ))}
          </nav>
          <CountryPicker markets={location.markets} current={market.country} hrefFor={(c) => href({ country: c, language: null })} />
          <nav aria-label="Language" className="flex shrink-0 gap-1">
            <Link
              href={href({ language: null })}
              className={`inline-flex h-9 items-center whitespace-nowrap rounded-full border px-3.5 text-[13px] ${!language ? "border-accent text-fg" : "border-border text-muted hover:text-fg"}`}
            >
              All languages
            </Link>
            {market.languages.map((l) => (
              <Link
                key={l}
                href={href({ language: l })}
                className={`inline-flex h-9 items-center whitespace-nowrap rounded-full border px-3.5 text-[13px] ${language === l ? "border-accent text-fg" : "border-border text-muted hover:text-fg"}`}
              >
                {languageName(l)}
              </Link>
            ))}
          </nav>
        </div>
      </header>

      {items.length === 0 ? (
        <p className="rounded-xl border border-border bg-surface p-10 text-center text-sm text-muted">
          No {labels.empty} known for {market.name} in this period.
        </p>
      ) : (
        <ShowMoreList initial={shownWeeks} className="flex flex-col gap-5 sm:gap-6">
          {weeks.map((week) => (
            <li key={week.start}>
              <section aria-labelledby={`week-${week.start}`} className="space-y-2">
                <h2 id={`week-${week.start}`} className="flex items-baseline gap-2 text-base font-semibold tracking-tight">
                  {week.label}
                  <span className="text-sm font-normal text-muted">{week.entries.length}</span>
                </h2>
                <ul className="grid grid-cols-2 gap-x-4 gap-y-6 sm:grid-cols-4 lg:grid-cols-6">
                  {week.entries.map((entry) => (
                    <li key={`${entry.itemId}-${entry.channel}`}>
                      <ItemCard
                        item={toSummary(entry)}
                        badge={when === "upcoming" ? `${channel === "ott" ? "From" : "Opens"} ${formatShortDate(entry.releaseDate)}` : formatShortDate(entry.releaseDate)}
                      />
                    </li>
                  ))}
                </ul>
              </section>
            </li>
          ))}
        </ShowMoreList>
      )}
    </>
  );
}

/** Monday (yyyy-mm-dd) of the week an ISO date falls in. */
function weekStart(date: string): string {
  const d = new Date(`${date.slice(0, 10)}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() - ((d.getUTCDay() + 6) % 7));
  return d.toISOString().slice(0, 10);
}

/** Entries grouped into Monday–Sunday weeks, keeping their order; labelled "This week", "Last week", "Next week" or a range. */
function groupByWeek(entries: ReleaseCalendarEntry[], today: string) {
  const thisWeek = weekStart(today);
  const shift = (start: string, days: number) => {
    const d = new Date(`${start}T00:00:00Z`);
    d.setUTCDate(d.getUTCDate() + days);
    return d.toISOString().slice(0, 10);
  };
  const groups: { start: string; label: string; entries: ReleaseCalendarEntry[] }[] = [];
  for (const entry of entries) {
    const start = weekStart(entry.releaseDate);
    let group = groups.find((g) => g.start === start);
    if (!group) {
      const label =
        start === thisWeek ? "This week" : start === shift(thisWeek, -7) ? "Last week" : start === shift(thisWeek, 7) ? "Next week" : `${formatShortDate(start)} – ${formatShortDate(shift(start, 6))}`;
      group = { start, label, entries: [] };
      groups.push(group);
    }
    group.entries.push(entry);
  }
  return groups;
}

function toSummary(entry: ReleaseCalendarEntry) {
  return {
    id: entry.itemId,
    kind: entry.kind,
    title: entry.title,
    originalTitle: entry.title,
    originalLanguage: entry.originalLanguage,
    releaseYear: Number(entry.releaseDate.slice(0, 4)),
    posterPath: entry.posterPath,
    voteAverage: entry.voteAverage,
    genres: [],
  };
}
