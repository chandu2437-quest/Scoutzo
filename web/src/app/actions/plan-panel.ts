"use server";

import { searchCatalogItems } from "@/lib/api/catalog";
import { listExperiences } from "@/lib/api/experiences";
import { getReleaseCalendar } from "@/lib/api/releases";
import { formatShortDate } from "@/lib/format";
import { getViewerLocation } from "@/lib/location";
import { isoDate, nativeFirst } from "@/lib/release-items";

/** A title or idea the plan's "Add something" panel can offer. */
export type PanelOption = { id: string; title: string; note: string | null; posterPath: string | null; experience: boolean };

/**
 * Movies for the panel: a title search when `query` is given, otherwise recent cinema releases and new on streaming in
 * the viewer's country (real release dates), the viewer's language first.
 */
export async function panelMovies(query: string | null): Promise<{ heading: string; items: PanelOption[] }[]> {
  const location = await getViewerLocation();
  const language = location.language;
  const q = query?.replace(/\s+/g, " ").trim().slice(0, 80);
  if (q) {
    const found = await searchCatalogItems({ q, sort: "popularity", pageSize: 12 });
    return [
      {
        heading: `Titles matching “${q}”`,
        items: (found.ok ? found.data.items : []).map((t) => ({
          id: t.id,
          title: t.title,
          note: [t.releaseYear, t.kind].filter(Boolean).join(" · "),
          posterPath: t.posterPath,
          experience: false,
        })),
      },
    ];
  }

  const today = isoDate();
  const [cinema, ott] = await Promise.all([
    getReleaseCalendar({ country: location.country, channel: "theatrical", from: isoDate(-42), to: today, order: "desc", pageSize: 30 }),
    getReleaseCalendar({ country: location.country, channel: "ott", from: isoDate(-60), to: today, order: "desc", pageSize: 30 }),
  ]);
  const toOption = (e: (typeof cinema.items)[number]): PanelOption => ({
    id: e.itemId,
    title: e.title,
    note: formatShortDate(e.releaseDate),
    posterPath: e.posterPath,
    experience: false,
  });
  const ordered = (items: typeof cinema.items) => nativeFirst(language, items.map((e) => ({ ...e, id: e.itemId }))).slice(0, 8).map(toOption);
  return [
    { heading: "Recent cinema releases", items: ordered(cinema.items) },
    { heading: "New on streaming", items: ordered(ott.items) },
  ].filter((g) => g.items.length > 0);
}

/** Ideas for the panel: the plan's occasion first, then any. */
export async function panelIdeas(occasion: string | null): Promise<PanelOption[]> {
  const ideas = await listExperiences({ occasion: occasion ?? undefined, pageSize: 24 });
  return ideas.items.map((e) => ({ id: e.id, title: e.title, note: e.summary, posterPath: null, experience: true }));
}

/** One page (12) of a title search, for the builder's picker "Show more"; null when the search failed. */
export async function searchMoviesPage(query: string, page: number): Promise<{ items: PanelOption[]; hasMore: boolean } | null> {
  const q = query.replace(/\s+/g, " ").trim().slice(0, 80);
  const n = Math.min(Math.max(Math.trunc(page) || 1, 1), 20);
  if (!q) return { items: [], hasMore: false };
  const found = await searchCatalogItems({ q, sort: "popularity", page: n, pageSize: 12 });
  if (!found.ok) return null;
  return {
    items: found.data.items.map((t) => ({
      id: t.id,
      title: t.title,
      note: [t.releaseYear, t.kind].filter(Boolean).join(" · "),
      posterPath: t.posterPath,
      experience: false,
    })),
    hasMore: n * found.data.pageSize < found.data.totalCount,
  };
}
