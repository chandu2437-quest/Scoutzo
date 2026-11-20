import Link from "next/link";
import type { CatalogItemSummary } from "@/lib/api/catalog";
import { ItemCard } from "./item-card";
import { ScrollRow } from "./scroll-row";

/** A row card: a catalog summary plus an optional short note on the poster (e.g. a release date). */
export type RowItem = CatalogItemSummary & { badge?: string };

/** A titled row of posters moved with arrow buttons, with an optional subtitle and "See all" link. */
export function TitleRow({ title, href, items, subtitle }: { title: string; href?: string; items: RowItem[]; subtitle?: string }) {
  const id = `row-${title.toLowerCase().replace(/[^a-z0-9]+/g, "-")}`;
  return (
    <section aria-labelledby={id} className="space-y-3">
      <div className="flex items-baseline justify-between gap-4">
        <div className="min-w-0">
          <h2 id={id} className="text-lg font-semibold tracking-tight">
            {title}
          </h2>
          {subtitle && <p className="text-xs text-muted">{subtitle}</p>}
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
    <div className="space-y-10" aria-label="Loading titles">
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
