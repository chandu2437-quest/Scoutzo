import Link from "next/link";
import type { CatalogItemSummary } from "@/lib/api/catalog";
import { ItemCard } from "./item-card";
import { ScrollRow } from "./scroll-row";
import { SectionTag } from "./section-tag";

/** A row card: a catalog summary plus an optional short note on the poster (e.g. a release date). */
export type RowItem = CatalogItemSummary & { badge?: string };

/**
 * A titled row of posters moved with arrow buttons, with an optional "See all" link. `tag` is one or two words highlighted
 * beside the title (e.g. "Telugu first"); `hint` is the longer explanation, shown only as its tooltip.
 */
export function TitleRow({ title, href, items, tag, hint }: { title: string; href?: string; items: RowItem[]; tag?: string; hint?: string }) {
  const id = `row-${title.toLowerCase().replace(/[^a-z0-9]+/g, "-")}`;
  return (
    <section aria-labelledby={id} className="space-y-2">
      <div className="flex items-center justify-between gap-4">
        <div className="flex min-w-0 items-center gap-2">
          <h2 id={id} className="truncate text-lg font-semibold tracking-tight">
            {title}
          </h2>
          {tag && <SectionTag hint={hint}>{tag}</SectionTag>}
        </div>
        {href && (
          <Link href={href} className="shrink-0 text-sm text-muted hover:text-accent">
            See all →
          </Link>
        )}
      </div>
      <ScrollRow label={title}>
        {items.map((item) => (
          <li key={item.id} className="w-36 shrink-0 snap-start sm:w-40">
            <ItemCard item={item} sizes="160px" badge={item.badge} />
          </li>
        ))}
      </ScrollRow>
    </section>
  );
}

export function TitleRowSkeleton({ rows = 1 }: { rows?: number }) {
  return (
    <div className="flex flex-col gap-4 sm:gap-6" aria-label="Loading titles">
      {Array.from({ length: rows }, (_, r) => (
        <div key={r} className="space-y-3">
          <div className="h-6 w-48 animate-pulse rounded bg-surface-2" />
          <div className="flex gap-4 overflow-hidden">
            {Array.from({ length: 8 }, (_, i) => (
              <div key={i} className="aspect-[2/3] w-36 shrink-0 animate-pulse rounded-lg bg-surface sm:w-40" />
            ))}
          </div>
        </div>
      ))}
    </div>
  );
}
