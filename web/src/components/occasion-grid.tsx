"use client";

import Link from "next/link";
import { useState } from "react";
import type { Occasion } from "@/lib/api/experiences";
import { OccasionIcon } from "./occasion-icon";

/** How many occasions phones show before "More" (spec: 3 per row, the sixth tile is More). */
const phoneCount = 5;

/**
 * The occasions as one-tap tiles: all 7 in one row from sm up; on phones 3 per row with the first five and a "More" tile
 * that reveals the rest. 44px+ touch targets.
 */
export function OccasionGrid({ occasions }: { occasions: Occasion[] }) {
  const [all, setAll] = useState(false);
  const tile = "group flex min-h-[4.5rem] w-full flex-col items-center justify-center gap-1.5 rounded-2xl px-1 py-2.5 text-center occasion-tile";
  const icon = "grid size-11 place-items-center rounded-full";
  // Each occasion keeps its own colour (seven soft pairs from globals.css).
  const colour = (i: number) => ({ "--tile-tint": `var(--tint-${(i % 7) + 1})`, "--tile-ink": `var(--ink-${(i % 7) + 1})` }) as React.CSSProperties;
  return (
    <nav aria-label="Occasions">
      <ul className="grid grid-cols-3 gap-2 sm:grid-cols-7 sm:gap-3">
        {occasions.map((o, i) => (
          <li key={o.code} className={!all && i >= phoneCount ? "hidden sm:block" : undefined}>
            <Link href={`/discover/${o.code}`} title={o.tagline} className={tile} style={colour(i)}>
              <span className={icon}>
                <OccasionIcon code={o.code} className="size-5" />
              </span>
              <span className="text-xs font-medium whitespace-nowrap sm:text-sm">{o.name}</span>
            </Link>
          </li>
        ))}
        {!all && occasions.length > phoneCount && (
          <li className="sm:hidden">
            <button type="button" onClick={() => setAll(true)} className={tile} style={colour(phoneCount)}>
              <span className={icon} aria-hidden>
                <svg viewBox="0 0 24 24" fill="currentColor" className="size-5">
                  <circle cx="5" cy="12" r="1.8" />
                  <circle cx="12" cy="12" r="1.8" />
                  <circle cx="19" cy="12" r="1.8" />
                </svg>
              </span>
              <span className="text-xs font-medium">More</span>
            </button>
          </li>
        )}
      </ul>
    </nav>
  );
}
