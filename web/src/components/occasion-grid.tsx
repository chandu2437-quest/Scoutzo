import Link from "next/link";
import type { Occasion } from "@/lib/api/experiences";
import { OccasionIcon } from "./occasion-icon";

/** The occasions as one-tap tiles: 4 per row on phones (two rows), all 7 in one row from sm up. 44px+ touch targets. */
export function OccasionGrid({ occasions }: { occasions: Occasion[] }) {
  return (
    <nav aria-label="Occasions">
      <ul className="grid grid-cols-4 gap-1.5 sm:grid-cols-7 sm:gap-2">
        {occasions.map((o) => (
          <li key={o.code}>
            <Link
              href={`/discover/${o.code}`}
              title={o.tagline}
              className="group flex min-h-[4.5rem] flex-col items-center justify-center gap-1.5 rounded-xl px-1 py-2 text-center transition hover:bg-surface focus-visible:bg-surface"
            >
              <span className="grid size-10 place-items-center rounded-full bg-bg/70 text-accent ring-1 ring-accent/25 transition group-hover:bg-accent group-hover:text-accent-fg">
                <OccasionIcon code={o.code} className="size-5" />
              </span>
              <span className="text-xs font-medium whitespace-nowrap sm:text-sm">{o.name}</span>
            </Link>
          </li>
        ))}
      </ul>
    </nav>
  );
}
