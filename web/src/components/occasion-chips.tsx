import Link from "next/link";
import type { Occasion } from "@/lib/api/experiences";
import { OccasionIcon } from "./occasion-icon";

/** The occasions as one compact row of chips (the full cards live on each occasion's page). */
export function OccasionChips({ occasions }: { occasions: Occasion[] }) {
  return (
    <nav aria-label="Occasions" className="-mx-4 flex gap-2 overflow-x-auto px-4 pb-1 sm:mx-0 sm:flex-wrap sm:px-0">
      {occasions.map((o) => (
        <Link
          key={o.code}
          href={`/discover/${o.code}`}
          title={o.tagline}
          className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-border bg-surface px-3 py-1.5 text-sm transition hover:border-accent hover:text-accent"
        >
          <OccasionIcon code={o.code} className="size-4 text-accent" />
          {o.name}
        </Link>
      ))}
    </nav>
  );
}
