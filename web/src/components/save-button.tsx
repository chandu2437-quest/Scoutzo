"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useCallback, useId, useRef, useState, useTransition } from "react";
import { createCollection, setSaved, type MembershipResult, type SavedRef } from "@/app/actions/collections";
import type { CollectionMembership } from "@/lib/api/session";
import { BookmarkIcon, ChevronDown } from "./icons";
import { useDismiss } from "./use-dismiss";

const primaryClass = "inline-flex h-8 items-center gap-1.5 px-3 text-[13px] font-semibold transition disabled:opacity-60";

/**
 * "Save" for a title or an experience: one click saves to the Watchlist; the menu saves to other collections or a new one.
 * `returnTo` is where sign-in comes back to (the page showing the button).
 */
export function SaveButton({ item, returnTo, initial }: { item: SavedRef; returnTo: string; initial: CollectionMembership[] | null }) {
  if (initial === null) {
    return (
      <Link
        href={`/login?next=${encodeURIComponent(returnTo)}`}
        className={`${primaryClass} rounded-lg border border-border hover:border-accent`}
      >
        <BookmarkIcon className="size-4" />
        Save
      </Link>
    );
  }
  return <SignedInSaveButton item={item} returnTo={returnTo} initial={initial} />;
}

function SignedInSaveButton({ item, returnTo, initial }: { item: SavedRef; returnTo: string; initial: CollectionMembership[] }) {
  const router = useRouter();
  const [membership, setMembership] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [pending, startTransition] = useTransition();
  const [open, setOpen] = useState(false);
  const [newName, setNewName] = useState("");
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const menuId = useId();
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);

  const watchlist = membership.find((m) => m.isDefault);
  const savedCount = membership.filter((m) => m.contains).length;
  const saved = savedCount > 0;

  const apply = (run: () => Promise<MembershipResult>) =>
    startTransition(async () => {
      const result = await run();
      if (result.ok) {
        setError(null);
        if (result.membership.length) setMembership(result.membership);
      } else if (result.signedOut) {
        router.push(`/login?next=${encodeURIComponent(returnTo)}`);
      } else {
        setError(result.error);
      }
    });

  return (
    <div ref={rootRef} className="relative inline-block">
      <div className={`inline-flex overflow-hidden rounded-lg ${saved ? "bg-accent text-accent-fg" : "border border-border"}`}>
        <button
          type="button"
          disabled={pending || !watchlist}
          onClick={() => watchlist && apply(() => setSaved(watchlist.id, item, !watchlist.contains))}
          aria-pressed={watchlist?.contains ?? false}
          className={`${primaryClass} ${saved ? "hover:opacity-90" : "hover:bg-surface"}`}
        >
          <BookmarkIcon className="size-4" filled={saved} />
          {saved ? (savedCount > 1 ? `Saved in ${savedCount}` : `Saved${watchlist?.contains ? "" : ` in ${membership.find((m) => m.contains)?.name}`}`) : "Save"}
        </button>
        <button
          ref={buttonRef}
          type="button"
          aria-label="Save to a collection"
          aria-expanded={open}
          aria-controls={menuId}
          onClick={() => setOpen((o) => !o)}
          className={`grid h-8 w-7 place-items-center border-l ${saved ? "border-accent-fg/20 hover:opacity-90" : "border-border hover:bg-surface"}`}
        >
          <ChevronDown className="size-4" />
        </button>
      </div>

      {open && (
        <div id={menuId} className="absolute left-0 z-30 mt-2 w-64 animate-[menu-in_120ms_ease-out] rounded-xl border border-border bg-surface p-1.5 shadow-2xl motion-reduce:animate-none">
          <p className="px-3 pt-2 pb-1 text-xs text-muted">Save to…</p>
          <ul>
            {membership.map((m) => (
              <li key={m.id}>
                <label className="flex cursor-pointer items-center gap-3 rounded-lg px-3 py-2 text-sm hover:bg-surface-2">
                  <input
                    type="checkbox"
                    checked={m.contains}
                    disabled={pending}
                    onChange={(e) => apply(() => setSaved(m.id, item, e.target.checked))}
                    className="size-4 accent-[var(--accent)]"
                  />
                  <span className="truncate">{m.name}</span>
                </label>
              </li>
            ))}
          </ul>
          <form
            className="mt-1 flex gap-2 border-t border-border p-2"
            onSubmit={(e) => {
              e.preventDefault();
              const name = newName.trim();
              if (!name) return;
              apply(() => createCollection(name, item));
              setNewName("");
            }}
          >
            <input
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              placeholder="New collection…"
              aria-label="New collection name"
              maxLength={60}
              className="h-9 min-w-0 flex-1 rounded-lg border border-border bg-bg px-2 text-sm outline-none focus:border-accent"
            />
            <button type="submit" disabled={pending || !newName.trim()} className="rounded-lg border border-border px-3 text-sm hover:border-accent disabled:opacity-50">
              Add
            </button>
          </form>
        </div>
      )}

      {error && (
        <p role="alert" className="mt-2 text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
