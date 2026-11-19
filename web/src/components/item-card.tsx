import Link from "next/link";
import type { CatalogItemSummary } from "@/lib/api/catalog";
import { formatRating } from "@/lib/format";
import { languageName } from "@/lib/languages";
import { Poster } from "./poster";

export function ItemCard({ item }: { item: CatalogItemSummary }) {
  return (
    <Link href={`/title/${item.id}`} className="group block focus-visible:outline-none">
      <div className="transition-transform duration-200 group-hover:-translate-y-0.5 group-focus-visible:ring-2 group-focus-visible:ring-accent rounded-lg">
        <Poster id={item.id} title={item.title} path={item.posterPath} />
      </div>
      <div className="mt-2 space-y-0.5">
        <h3 className="line-clamp-1 text-sm font-medium text-fg group-hover:text-accent">{item.title}</h3>
        <p className="flex items-center gap-1.5 text-xs text-muted">
          <span>{item.releaseYear ?? "TBA"}</span>
          <span aria-hidden>·</span>
          <span>{languageName(item.originalLanguage)}</span>
          <span aria-hidden>·</span>
          <span className="capitalize">{item.kind}</span>
          <span className="ml-auto inline-flex items-center gap-0.5 font-medium text-fg" title="Average rating">
            <span aria-hidden className="text-accent">★</span>
            {formatRating(item.voteAverage)}
          </span>
        </p>
      </div>
    </Link>
  );
}
