import Link from "next/link";
import { ItemCard } from "./item-card";
import { ScrollRow } from "./scroll-row";
import { SectionTag } from "./section-tag";
import type { RowItem } from "./title-row";

/** A compact panel with a title, an optional tag, "View all" and one scrolling row of small posters (Home's watch panels). */
export function PosterPanel({ id, title, tag, hint, href, items }: { id: string; title: string; tag?: string; hint?: string; href: string; items: RowItem[] }) {
  return (
    <section aria-labelledby={id} className="flex min-w-0 flex-col gap-3 overflow-hidden rounded-2xl border border-border bg-surface p-4">
      <div className="flex items-center justify-between gap-3">
        <div className="flex min-w-0 items-center gap-2">
          <h2 id={id} className="truncate text-base font-semibold tracking-tight">
            {title}
          </h2>
          {tag && <SectionTag hint={hint}>{tag}</SectionTag>}
        </div>
        <Link href={href} className="shrink-0 text-sm text-muted hover:text-accent">
          View all →
        </Link>
      </div>
      <ScrollRow inset label={title}>
        {items.map((item) => (
          <li key={item.id} className="w-28 shrink-0 snap-start sm:w-32">
            <ItemCard item={item} sizes="128px" badge={item.badge} />
          </li>
        ))}
      </ScrollRow>
    </section>
  );
}
