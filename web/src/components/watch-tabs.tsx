"use client";

import Link from "next/link";
import { useState } from "react";
import { ItemCard } from "./item-card";
import { ScrollRow } from "./scroll-row";
import type { RowItem } from "./title-row";

/** `hint`: what the tab shows, as its tooltip (no extra line under the heading). */
type Tab = { key: string; label: string; hint: string; href: string; items: RowItem[] };

/** One movie row with tabs (e.g. In theatres / New on OTT), so Home shows one strip of posters instead of several. */
export function WatchTabs({ tabs }: { tabs: Tab[] }) {
  const available = tabs.filter((t) => t.items.length > 0);
  const [active, setActive] = useState(available[0]?.key);
  const tab = available.find((t) => t.key === active) ?? available[0];
  if (!tab) return null;

  return (
    <section aria-labelledby="watch" className="space-y-2">
      <div className="flex items-center justify-between gap-2 sm:gap-4">
        <div className="flex min-w-0 items-center gap-2 sm:gap-3">
          {/* "Watch" on phones so the heading, both tabs and "See all" stay on one line. */}
          <h2 id="watch" className="shrink-0 whitespace-nowrap text-lg font-semibold tracking-tight">
            <span className="sm:hidden">Watch</span>
            <span className="hidden sm:inline">What to watch</span>
          </h2>
          <div role="tablist" aria-label="What to watch" className="flex shrink-0 rounded-full bg-surface p-0.5 text-sm">
            {available.map((t) => (
              <button
                key={t.key}
                type="button"
                role="tab"
                aria-selected={t.key === tab.key}
                title={t.hint}
                onClick={() => setActive(t.key)}
                className={`whitespace-nowrap rounded-full px-2.5 py-1 transition sm:px-3 ${t.key === tab.key ? "bg-accent font-medium text-accent-fg" : "text-muted hover:text-fg"}`}
              >
                {t.label}
              </button>
            ))}
          </div>
        </div>
        <Link href={tab.href} className="shrink-0 whitespace-nowrap text-sm text-muted hover:text-accent">
          See all →
        </Link>
      </div>
      <ScrollRow label={tab.label}>
        {tab.items.map((item) => (
          <li key={item.id} className="w-32 shrink-0 snap-start sm:w-36">
            <ItemCard item={item} sizes="144px" badge={item.badge} />
          </li>
        ))}
      </ScrollRow>
    </section>
  );
}
