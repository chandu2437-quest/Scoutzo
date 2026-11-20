import type { RowItem } from "@/components/title-row";
import type { ReleaseCalendarEntry } from "@/lib/api/releases";

/** A release-calendar entry as a poster-row item, with a short note on the poster (e.g. the date). */
export function releaseToItem(entry: ReleaseCalendarEntry, badge: string): RowItem {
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
    badge,
  };
}

/** Items in `language` first (keeping each group's order), without duplicates. */
export function nativeFirst<T extends { id: string; originalLanguage: string }>(language: string, ...lists: T[][]): T[] {
  const seen = new Set<string>();
  const all = lists.flat().filter((item) => !seen.has(item.id) && seen.add(item.id));
  return [...all.filter((i) => i.originalLanguage === language), ...all.filter((i) => i.originalLanguage !== language)];
}

/** Today (UTC) shifted by some days, as yyyy-MM-dd. Call only at request time (after `connection()`): it reads the clock. */
export function isoDate(offsetDays = 0): string {
  const date = new Date();
  date.setUTCDate(date.getUTCDate() + offsetDays);
  return date.toISOString().slice(0, 10);
}
