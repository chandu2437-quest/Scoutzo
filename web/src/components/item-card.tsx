import Link from "next/link";
import type { CatalogItemSummary } from "@/lib/api/catalog";
import { formatRating } from "@/lib/format";
import { languageName } from "@/lib/languages";
import { Poster } from "./poster";

/** A poster card. `badge` overlays a short note on the poster, e.g. a release date ("Opens 27 Nov"). */
export function ItemCard({ item, sizes, badge }: { item: CatalogItemSummary; sizes?: string; badge?: string }) {
  return (
    <Link href={`/title/${item.id}`} className="group block focus-visible:outline-none">
      <div className="relative transition-transform duration-200 group-hover:-translate-y-0.5 group-focus-visible:ring-2 group-focus-visible:ring-accent rounded-lg">
        <Poster id={item.id} title={item.title} path={item.posterPath} sizes={sizes} />
        {badge && (
          <span className="absolute bottom-2 left-2 rounded-md bg-bg/85 px-2 py-0.5 text-xs font-semibold text-fg backdrop-blur">{badge}</span>
        )}
      </div>
      <div className="mt-2 space-y-0.5">
        <h3 className="line-clamp-1 text-sm font-medium text-fg group-hover:text-accent">{item.title}</h3>
        <p className="flex items-center gap-1.5 text-xs text-muted">
          {/* Year · language · kind shortens with an ellipsis on narrow cards; the rating keeps its space. */}
          <span className="min-w-0 truncate">
            {item.releaseYear ?? "TBA"} · {languageName(item.originalLanguage)} · <span className="capitalize">{item.kind}</span>
          </span>
          {item.voteAverage > 0 && (
            <span className="ml-auto inline-flex shrink-0 items-center gap-0.5 font-medium text-fg" title="Average rating">
              <span aria-hidden className="text-accent">★</span>
              {formatRating(item.voteAverage)}
            </span>
          )}
        </p>
      </div>
    </Link>
  );
}
