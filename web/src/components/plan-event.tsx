"use client";

import { useCallback, useRef, useState, useTransition } from "react";
import {
  deletePlan,
  renamePlan,
  setGuests,
  setPlanStatus,
  sharePlan,
  unsharePlan,
} from "@/app/actions/plans";
import { useDismiss } from "./use-dismiss";

const chipButton =
  "inline-flex h-8 items-center gap-1.5 rounded-lg border border-border bg-bg/70 px-3 text-[13px] font-semibold transition hover:border-accent disabled:opacity-60";

/** The event's title, edited in place (✎). */
export function EventTitle({
  planId,
  title,
}: {
  planId: string;
  title: string;
}) {
  const [editing, setEditing] = useState(false);
  const [value, setValue] = useState(title);
  const [error, setError] = useState<string | null>(null);
  const [pending, start] = useTransition();

  if (!editing) {
    return (
      <h1 className="group flex items-start gap-2 text-2xl leading-tight font-semibold tracking-tight sm:text-3xl">
        <span className="min-w-0 break-words">{title}</span>
        <button
          type="button"
          onClick={() => setEditing(true)}
          aria-label="Rename the plan"
          title="Rename"
          className="mt-1 grid size-7 shrink-0 place-items-center rounded-full text-base text-muted hover:bg-surface hover:text-accent"
        >
          ✎
        </button>
      </h1>
    );
  }

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        start(async () => {
          const result = await renamePlan(planId, value);
          if (result.error) setError(result.error);
          else setEditing(false);
        });
      }}
      className="flex flex-wrap items-center gap-2"
    >
      <input
        autoFocus
        value={value}
        onChange={(e) => setValue(e.target.value)}
        maxLength={120}
        required
        aria-label="Plan title"
        className="h-11 min-w-0 flex-1 rounded-lg border border-accent bg-bg px-3 text-xl font-semibold outline-none"
      />
      <button
        type="submit"
        disabled={pending}
        className="h-11 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg"
      >
        Save
      </button>
      <button
        type="button"
        onClick={() => (setEditing(false), setValue(title))}
        className="h-11 px-2 text-sm text-muted"
      >
        Cancel
      </button>
      {error && <p className="w-full text-sm text-danger">{error}</p>}
    </form>
  );
}

/** Who's coming: "You + Ravi, Priya" with + Invite to add a name and × to remove one (names only). */
export function GuestList({
  planId,
  guests,
}: {
  planId: string;
  guests: string[];
}) {
  const [adding, setAdding] = useState(false);
  const [name, setName] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [pending, start] = useTransition();
  const save = (next: string[]) =>
    start(async () => {
      const result = await setGuests(planId, next);
      setError(result.error ?? null);
      if (!result.error) {
        setName("");
        setAdding(false);
      }
    });

  return (
    <div className="flex flex-wrap items-center gap-1.5 text-sm">
      <span aria-hidden>👥</span>
      <span className="font-medium">You</span>
      {guests.map((g) => (
        <span
          key={g}
          className="inline-flex h-7 items-center gap-1 rounded-full bg-bg/80 pl-2.5 pr-1 text-[13px] ring-1 ring-border"
        >
          {g}
          <button
            type="button"
            disabled={pending}
            onClick={() => save(guests.filter((x) => x !== g))}
            aria-label={`Remove ${g}`}
            className="grid size-5 place-items-center rounded-full text-xs text-muted hover:bg-surface hover:text-danger"
          >
            ×
          </button>
        </span>
      ))}
      {adding ? (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            if (name.trim()) save([...guests, name.trim()]);
          }}
          className="flex items-center gap-1"
        >
          <input
            autoFocus
            value={name}
            onChange={(e) => setName(e.target.value)}
            maxLength={50}
            placeholder="Friend's name"
            aria-label="Friend's name"
            className="h-7 w-36 rounded-full border border-accent bg-bg px-3 text-[13px] outline-none"
          />
          <button
            type="submit"
            disabled={pending}
            className="h-7 rounded-full bg-accent px-3 text-xs font-semibold text-accent-fg"
          >
            Add
          </button>
          <button
            type="button"
            onClick={() => setAdding(false)}
            className="h-7 px-1 text-xs text-muted"
          >
            Cancel
          </button>
        </form>
      ) : (
        <button
          type="button"
          onClick={() => setAdding(true)}
          className="h-7 rounded-full px-2.5 text-[13px] font-semibold text-accent hover:bg-accent/10"
        >
          + Invite
        </button>
      )}
      {error && <span className="w-full text-xs text-danger">{error}</span>}
    </div>
  );
}

/** Share with friends: makes a read-only link (no account needed), copies or shares it, and can turn it off. */
export type PlanSharingInfo = {
  createdAt: string;
  expiresAt: string | null;
  showCosts: boolean;
} | null;

const shareKey = (planId: string) => `scoutzo-share-${planId}`;

/** The link made on this device, while it's still the plan's current link (the server keeps only a hash of it). */
function rememberedToken(
  planId: string,
  sharing: PlanSharingInfo,
): string | null {
  if (!sharing) return null;
  try {
    const saved = JSON.parse(
      localStorage.getItem(shareKey(planId)) ?? "null",
    ) as { token: string; at: number } | null;
    return saved &&
      Math.abs(saved.at - Date.parse(sharing.createdAt)) < 5 * 60_000
      ? saved.token
      : null;
  } catch {
    return null;
  }
}

/**
 * Share (spec v4 §14): off by default. Choose how long the link works (7 days, 30 days, no expiry) and whether friends
 * see costs and the budget, then copy or send it. "New link" replaces it (the old one stops), "Stop sharing" ends it.
 * The link is shown again only on the device that made it.
 */
export function ShareEvent({
  planId,
  title,
  sharing,
}: {
  planId: string;
  title: string;
  sharing: PlanSharingInfo;
}) {
  const [open, setOpen] = useState(false);
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [expiry, setExpiry] = useState<"7d" | "30d" | "never">("30d");
  const [showCosts, setShowCosts] = useState(false);
  const [pending, start] = useTransition();
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);
  const known = token ?? (open ? rememberedToken(planId, sharing) : null);
  const url = known && sharing ? `${window.location.origin}/p/${known}` : null;
  const until = sharing?.expiresAt
    ? new Date(sharing.expiresAt).toLocaleDateString(undefined, {
        day: "numeric",
        month: "short",
        year: "numeric",
      })
    : null;

  const create = () =>
    start(async () => {
      setError(null);
      const result = await sharePlan(planId, { expiry, showCosts });
      if ("error" in result) {
        setError(result.error);
        return;
      }
      try {
        localStorage.setItem(
          shareKey(planId),
          JSON.stringify({ token: result.token, at: Date.now() }),
        );
      } catch {}
      setToken(result.token);
    });
  const copy = async (text: string) => {
    try {
      await navigator.clipboard.writeText(text);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {}
  };
  const small =
    "h-9 rounded-lg border border-border px-3 text-sm hover:border-accent";

  const options = (
    <div className="space-y-2">
      <fieldset className="space-y-1">
        <legend className="text-xs text-muted">Link works for</legend>
        <div className="flex gap-1.5">
          {(
            [
              ["7d", "7 days"],
              ["30d", "30 days"],
              ["never", "No expiry"],
            ] as const
          ).map(([value, label]) => (
            <label
              key={value}
              className={`inline-flex h-9 cursor-pointer items-center rounded-full border px-3 text-sm ${expiry === value ? "border-accent bg-accent/10 text-accent" : "border-border"}`}
            >
              <input
                type="radio"
                name="share-expiry"
                value={value}
                checked={expiry === value}
                onChange={() => setExpiry(value)}
                className="sr-only"
              />
              {label}
            </label>
          ))}
        </div>
      </fieldset>
      <label className="flex items-center gap-2 text-sm">
        <input
          type="checkbox"
          checked={showCosts}
          onChange={(e) => setShowCosts(e.target.checked)}
          className="size-4 accent-[var(--accent)]"
        />
        Show estimated costs and the budget
      </label>
    </div>
  );

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={buttonRef}
        type="button"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className={`${chipButton} ${sharing ? "border-accent text-accent" : ""}`}
      >
        <svg
          aria-hidden
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
          className="size-4"
        >
          <path d="M4 12v7a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-7M16 6l-4-4-4 4M12 2v13" />
        </svg>
        {sharing ? "Shared" : "Share"}
      </button>
      {open && (
        <div
          role="dialog"
          aria-label="Share with friends"
          className="absolute top-full left-0 z-30 mt-2 w-[min(24rem,calc(100vw-2rem))] space-y-3 rounded-xl border border-border bg-bg p-3 shadow-xl"
        >
          <p className="text-sm font-semibold">Share with friends</p>
          {!sharing ? (
            <>
              <p className="text-xs text-muted">
                Anyone with the link can view the plan, with no sign-in: time,
                steps, places and who&apos;s coming. Your notes stay private. A
                forwarded link works for whoever has it.
              </p>
              {options}
              <button
                type="button"
                disabled={pending}
                onClick={create}
                className="h-10 w-full rounded-lg bg-accent text-sm font-semibold text-accent-fg disabled:opacity-60"
              >
                {pending ? "Making a link…" : "Create link"}
              </button>
            </>
          ) : url ? (
            <>
              <input
                readOnly
                value={url}
                onFocus={(e) => e.currentTarget.select()}
                aria-label="Share link"
                className="h-9 w-full rounded-lg border border-border bg-surface px-2 text-xs"
              />
              <p className="text-xs text-muted">
                {until ? `Works until ${until}` : "No expiry"} ·{" "}
                {sharing.showCosts ? "costs shown" : "costs hidden"}
              </p>
              <div className="flex flex-wrap gap-2">
                <button
                  type="button"
                  onClick={async () => {
                    try {
                      if (navigator.share)
                        await navigator.share({ title, url });
                      else await copy(url);
                    } catch {
                      // Cancelled.
                    }
                  }}
                  className="h-9 rounded-lg bg-accent px-3 text-sm font-semibold text-accent-fg"
                >
                  Send
                </button>
                <button
                  type="button"
                  onClick={() => copy(url)}
                  className={small}
                  aria-live="polite"
                >
                  {copied ? "✓ Copied" : "Copy"}
                </button>
                <a
                  href={`https://wa.me/?text=${encodeURIComponent(`${title}: ${url}`)}`}
                  target="_blank"
                  rel="noopener noreferrer"
                  className={`${small} inline-flex items-center`}
                >
                  WhatsApp
                </a>
                <a
                  href={url}
                  target="_blank"
                  rel="noopener noreferrer"
                  className={`${small} inline-flex items-center`}
                >
                  Preview
                </a>
              </div>
            </>
          ) : (
            <p className="text-xs text-muted">
              Sharing is on ({until ? `until ${until}` : "no expiry"}). The link
              was made on another device, and for safety Scoutzo keeps only a
              fingerprint of it, so it can&apos;t be shown here. Make a new link
              to copy it here (the old one stops working).
            </p>
          )}
          {sharing && (
            <details className="text-sm">
              <summary className="cursor-pointer text-accent">
                New link or settings
              </summary>
              <div className="mt-2 space-y-2">
                {options}
                <button
                  type="button"
                  disabled={pending}
                  onClick={create}
                  className={`${small} w-full`}
                >
                  {pending
                    ? "Making a link…"
                    : "Make a new link (the old one stops working)"}
                </button>
              </div>
            </details>
          )}
          {sharing && (
            <button
              type="button"
              disabled={pending}
              onClick={() =>
                start(async () => {
                  await unsharePlan(planId);
                  setToken(null);
                  try {
                    localStorage.removeItem(shareKey(planId));
                  } catch {}
                })
              }
              className="h-9 text-sm text-muted hover:text-danger"
            >
              Stop sharing
            </button>
          )}
          {error && <p className="text-sm text-danger">{error}</p>}
        </div>
      )}
    </div>
  );
}

/** ⋯ menu: status changes that fit (schedule, done, back to draft, cancel) and delete. */
export function EventMenu({
  planId,
  status,
  hasDate,
}: {
  planId: string;
  status: string;
  hasDate: boolean;
}) {
  const [open, setOpen] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [pending, start] = useTransition();
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);
  const set = (next: "draft" | "scheduled" | "completed" | "cancelled") =>
    start(async () => {
      const result = await setPlanStatus(planId, next);
      setError(result.error ?? null);
      if (!result.error) setOpen(false);
    });
  const item =
    "block w-full rounded-lg px-3 py-2 text-left text-sm hover:bg-surface-2 disabled:opacity-50";

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={buttonRef}
        type="button"
        aria-expanded={open}
        aria-label="More actions"
        onClick={() => setOpen((o) => !o)}
        className={chipButton}
      >
        ⋯
      </button>
      {open && (
        <div className="absolute top-full right-0 z-30 mt-2 w-56 rounded-xl border border-border bg-bg p-1.5 shadow-xl">
          {status === "draft" && (
            <button
              type="button"
              disabled={pending || !hasDate}
              onClick={() => set("scheduled")}
              className={item}
              title={hasDate ? undefined : "Pick a date first"}
            >
              Schedule it{hasDate ? "" : " (pick a date first)"}
            </button>
          )}
          {status === "scheduled" && (
            <>
              <button
                type="button"
                disabled={pending}
                onClick={() => set("completed")}
                className={item}
              >
                Mark as done
              </button>
              <button
                type="button"
                disabled={pending}
                onClick={() => set("draft")}
                className={item}
              >
                Back to draft
              </button>
            </>
          )}
          {(status === "completed" || status === "cancelled") && (
            <button
              type="button"
              disabled={pending}
              onClick={() => set("draft")}
              className={item}
            >
              Plan it again
            </button>
          )}
          {status !== "cancelled" && status !== "completed" && (
            <button
              type="button"
              disabled={pending}
              onClick={() => set("cancelled")}
              className={item}
            >
              Cancel plan
            </button>
          )}
          <button
            type="button"
            disabled={pending}
            onClick={() => {
              if (confirm("Delete this plan and everything in it?"))
                start(() => deletePlan(planId));
            }}
            className={`${item} text-danger`}
          >
            Delete plan
          </button>
          {error && <p className="px-3 py-1 text-xs text-danger">{error}</p>}
        </div>
      )}
    </div>
  );
}
