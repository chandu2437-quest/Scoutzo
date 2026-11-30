"use client";

import { Children, useState } from "react";

/**
 * Shows the first `initial` items, then "Show N more" reveals the rest (already loaded: no new request). `after` is shown
 * once everything loaded is on the page (e.g. a "Load more" that asks for the next page).
 */
export function ShowMoreList({ initial, className, children, after }: { initial: number; className?: string; children: React.ReactNode; after?: React.ReactNode }) {
  const [open, setOpen] = useState(false);
  const items = Children.toArray(children);
  const hidden = items.length - initial;
  return (
    <>
      <ul className={className}>{open || hidden <= 0 ? items : items.slice(0, initial)}</ul>
      {!open && hidden > 0 && (
        <button
          type="button"
          onClick={() => setOpen(true)}
          className="mx-auto flex h-10 w-fit items-center rounded-full border border-border bg-surface px-5 text-sm font-medium hover:border-accent hover:text-accent"
        >
          Show {hidden} more
        </button>
      )}
      {(open || hidden <= 0) && after}
    </>
  );
}
