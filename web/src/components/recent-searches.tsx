"use client";

import Link from "next/link";
import { useState, useTransition } from "react";
import { clearSearches, forgetSearch } from "@/app/actions/searches";

export type RecentSearchItem = { id: string; kind: string; value: string; label: string | null; searchedAt: string };

const kindNames: Record<string, string> = { cuisine: "Cuisine", area: "Area", idea: "Idea", movie: "Search" };

/** What Scoutzo remembers from the visitor's searches, with delete and clear. */
export function RecentSearches({ items }: { items: RecentSearchItem[] }) {
  const [pending, start] = useTransition();
  const [error, setError] = useState<string | null>(null);

  if (items.length === 0) {
    return <p className="text-sm text-muted">Nothing yet. Cuisines and areas you search, ideas you open and titles you look up will show here.</p>;
  }

  const run = (action: () => Promise<boolean>) =>
    start(async () => {
      setError((await action()) ? null : "Couldn't update your searches. Please try again.");
    });

  return (
    <div className="space-y-3">
      <ul className="divide-y divide-border rounded-xl border border-border">
        {items.map((s) => (
          <li key={s.id} className="flex items-center gap-3 px-3 py-2 text-sm">
            <span className="w-16 shrink-0 text-xs text-muted">{kindNames[s.kind] ?? s.kind}</span>
            <span className="min-w-0 flex-1 truncate">
              {s.kind === "idea" ? (
                <Link href={`/experiences/${s.value}`} className="hover:text-accent hover:underline">
                  {s.label ?? "An idea"}
                </Link>
              ) : s.kind === "movie" ? (
                <Link href={`/browse?q=${encodeURIComponent(s.value)}`} className="hover:text-accent hover:underline">
                  {s.value}
                </Link>
              ) : (
                (s.label ?? s.value)
              )}
            </span>
            <time dateTime={s.searchedAt} className="hidden shrink-0 text-xs text-muted sm:inline">
              {new Date(s.searchedAt).toLocaleDateString(undefined, { day: "numeric", month: "short" })}
            </time>
            <button
              type="button"
              disabled={pending}
              onClick={() => run(() => forgetSearch(s.id))}
              aria-label={`Forget ${s.label ?? s.value}`}
              className="shrink-0 rounded-md px-2 py-1 text-xs text-muted hover:text-danger disabled:opacity-60"
            >
              Remove
            </button>
          </li>
        ))}
      </ul>
      <div className="flex items-center gap-3">
        <button
          type="button"
          disabled={pending}
          onClick={() => run(clearSearches)}
          className="rounded-lg border border-border px-3 py-1.5 text-sm hover:border-danger hover:text-danger disabled:opacity-60"
        >
          Clear all
        </button>
        {error && <span className="text-sm text-danger">{error}</span>}
      </div>
    </div>
  );
}
