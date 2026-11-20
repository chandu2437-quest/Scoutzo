import Link from "next/link";
import type { Market } from "@/lib/api/reference";

/**
 * Switches the `country` query value. URL-based for now; once Users exists, the default comes from
 * the user's preferences instead of the first configured market.
 */
export function CountryPicker({ markets, current, hrefFor }: { markets: Market[]; current: string; hrefFor: (country: string) => string }) {
  return (
    <div role="group" aria-label="Country" className="inline-flex rounded-lg border border-border p-0.5 text-xs">
      {markets.map((m) => {
        const active = m.country === current;
        return (
          <Link
            key={m.country}
            href={hrefFor(m.country)}
            scroll={false}
            aria-current={active ? "true" : undefined}
            title={m.name}
            className={`rounded-md px-2.5 py-1 font-medium ${active ? "bg-accent text-accent-fg" : "text-muted hover:text-fg"}`}
          >
            {m.country}
          </Link>
        );
      })}
    </div>
  );
}
