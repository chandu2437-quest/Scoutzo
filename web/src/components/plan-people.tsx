"use client";

import { useEffect, useState, useTransition } from "react";
import {
  addInvite,
  decideExtras,
  newInviteLink,
  removeInvite,
  updateRsvpSettings,
  type PlanPeople,
} from "@/app/actions/rsvp";

type Invitation = PlanPeople["invitations"][number];

const linkKey = (id: string) => `scoutzo-invite-${id}`;

/** A guest's link made on this device (only its hash is kept on the server, so it can't be shown again elsewhere). */
function remembered(id: string): string | null {
  try {
    return localStorage.getItem(linkKey(id));
  } catch {
    return null;
  }
}

function remember(id: string, token: string) {
  try {
    localStorage.setItem(linkKey(id), token);
  } catch {}
}

const badges: Record<string, { label: string; className: string }> = {
  going: { label: "Going", className: "bg-emerald-500/15 text-emerald-600" },
  maybe: { label: "Maybe", className: "bg-accent/15 text-accent" },
  declined: { label: "Can't make it", className: "bg-surface-2 text-muted" },
  pending: { label: "Waiting", className: "bg-surface-2 text-muted" },
};

/**
 * Guests & RSVP (spec v4 §24) for the organizer: the headcount, each guest with their answer and personal link (Copy /
 * WhatsApp), extras to approve, and the RSVP settings (extras, capacity, approval, deadline).
 */
export function PeoplePanel({
  planId,
  title,
  people,
}: {
  planId: string;
  title: string;
  people: PlanPeople;
}) {
  const [name, setName] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [links, setLinks] = useState<Record<string, string>>({});
  const [pending, start] = useTransition();
  const h = people.headcount;

  // Links made on this device, read after hydration (browser storage isn't available on the server).
  const ids = people.invitations.map((i) => i.id).join(",");
  useEffect(() => {
    const found: Record<string, string> = {};
    for (const id of ids.split(",").filter(Boolean)) {
      const token = remembered(id);
      if (token) found[id] = token;
    }
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setLinks((l) => ({ ...found, ...l }));
  }, [ids]);
  const linkFor = (i: Invitation) => links[i.id] ?? null;
  const urlFor = (token: string) => `${window.location.origin}/i/${token}`;

  const invite = () =>
    start(async () => {
      setError(null);
      const result = await addInvite(planId, name);
      if (!result.ok) return setError(result.error);
      remember(result.data.invitation.id, result.data.token);
      setLinks((l) => ({
        ...l,
        [result.data.invitation.id]: result.data.token,
      }));
      setName("");
    });

  return (
    <section
      id="people"
      aria-labelledby="people-heading"
      className="space-y-3 rounded-2xl border border-border bg-surface p-4 sm:p-5"
    >
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 id="people-heading" className="text-lg font-semibold">
          Guests & RSVP
        </h2>
        <p className="text-sm text-muted" aria-live="polite">
          <span className="font-semibold text-fg">{h.confirmed}</span> confirmed
          (you included)
          {h.capacity != null && ` of ${h.capacity}`} · {h.maybe} maybe ·{" "}
          {h.declined} can&apos;t · {h.pending} waiting
          {h.extrasAwaitingApproval > 0 &&
            ` · ${h.extrasAwaitingApproval} extra to approve`}
        </p>
      </div>

      <form
        onSubmit={(e) => {
          e.preventDefault();
          if (name.trim()) invite();
        }}
        className="flex gap-2"
      >
        <input
          value={name}
          onChange={(e) => setName(e.target.value)}
          maxLength={50}
          placeholder="Invite someone by name"
          aria-label="Guest name"
          className="h-11 min-w-0 flex-1 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent"
        />
        <button
          type="submit"
          disabled={pending || !name.trim()}
          className="h-11 shrink-0 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg disabled:opacity-60"
        >
          + Invite
        </button>
      </form>
      <p className="text-xs text-muted">
        Each guest gets a personal link to answer (no account needed). Send it
        yourself: Send, WhatsApp or Copy link (Scoutzo never sees your
        contacts).
      </p>
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      {people.invitations.length > 0 && (
        <ul className="divide-y divide-border rounded-xl border border-border bg-bg">
          {people.invitations.map((i) => (
            <Guest
              key={i.id}
              planId={planId}
              title={title}
              invitation={i}
              token={linkFor(i)}
              urlFor={urlFor}
              onLink={(t) => setLinks((l) => ({ ...l, [i.id]: t }))}
            />
          ))}
        </ul>
      )}

      <Settings planId={planId} settings={people.settings} />
    </section>
  );
}

function Guest({
  planId,
  title,
  invitation: i,
  token,
  urlFor,
  onLink,
}: {
  planId: string;
  title: string;
  invitation: Invitation;
  token: string | null;
  urlFor: (token: string) => string;
  onLink: (token: string) => void;
}) {
  const [pending, start] = useTransition();
  const [copied, setCopied] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const badge = badges[i.status] ?? badges.pending;
  const awaiting = i.extrasRequested - i.extrasApproved;
  const small =
    "inline-flex h-9 items-center rounded-lg border border-border px-2.5 text-[13px] hover:border-accent disabled:opacity-60";

  const makeLink = () =>
    start(async () => {
      if (
        i.hasLink &&
        !confirm(
          `Make a new link for ${i.name}? Their old link will stop working.`,
        )
      )
        return;
      const result = await newInviteLink(planId, i.id);
      if (!result.ok) return setError(result.error);
      remember(i.id, result.data.token);
      onLink(result.data.token);
    });

  return (
    <li className="space-y-1.5 p-3">
      <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
        <span className="font-medium">{i.name}</span>
        {i.responseName && i.responseName !== i.name && (
          <span className="text-xs text-muted">
            replied as {i.responseName}
          </span>
        )}
        <span
          className={`rounded-full px-2 py-0.5 text-[11px] font-semibold ${badge.className}`}
        >
          {badge.label}
          {i.status === "going" &&
            i.extrasApproved > 0 &&
            ` +${i.extrasApproved}`}
        </span>
        <span className="ml-auto flex flex-wrap gap-1.5">
          {token ? (
            <>
              {/* The phone's own share sheet (Messages, Telegram, …): no contacts access; falls back to copying. */}
              <button
                type="button"
                onClick={async () => {
                  const url = urlFor(token);
                  try {
                    if (navigator.share) {
                      await navigator.share({
                        title,
                        text: `You're invited: ${title}. Tell me if you can come:`,
                        url,
                      });
                    } else {
                      await navigator.clipboard.writeText(url);
                      setCopied(true);
                      setTimeout(() => setCopied(false), 2000);
                    }
                  } catch {
                    // Share sheet closed.
                  }
                }}
                className="inline-flex h-9 items-center rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg"
              >
                Send
              </button>
              <button
                type="button"
                onClick={async () => {
                  try {
                    await navigator.clipboard.writeText(urlFor(token));
                    setCopied(true);
                    setTimeout(() => setCopied(false), 2000);
                  } catch {}
                }}
                className={small}
              >
                {copied ? "✓ Copied" : "Copy link"}
              </button>
              <a
                href={`https://wa.me/?text=${encodeURIComponent(`You're invited: ${title}. Tell me if you can come: ${urlFor(token)}`)}`}
                target="_blank"
                rel="noopener noreferrer"
                className={small}
              >
                WhatsApp
              </a>
            </>
          ) : (
            <button
              type="button"
              disabled={pending}
              onClick={makeLink}
              className={small}
              title={
                i.hasLink ? "The link was made on another device" : undefined
              }
            >
              {i.hasLink ? "New link" : "Get link"}
            </button>
          )}
          <button
            type="button"
            disabled={pending}
            aria-label={`Remove ${i.name}`}
            onClick={() =>
              confirm(
                `Remove ${i.name} from the plan? Their link will stop working.`,
              ) &&
              start(async () => {
                const result = await removeInvite(planId, i.id);
                if (!result.ok) setError(result.error);
              })
            }
            className="inline-flex size-9 items-center justify-center rounded-lg text-muted hover:text-danger"
          >
            ×
          </button>
        </span>
      </div>
      {i.note && <p className="text-xs text-muted">📝 {i.note}</p>}
      {awaiting > 0 && i.status === "going" && (
        <p className="flex flex-wrap items-center gap-2 text-sm">
          <span>
            Asks to bring {awaiting} more {awaiting === 1 ? "guest" : "guests"}
          </span>
          <button
            type="button"
            disabled={pending}
            onClick={() =>
              start(
                async () =>
                  void (await decideExtras(planId, i.id, true).then(
                    (r) => !r.ok && setError(r.error),
                  )),
              )
            }
            className="h-9 rounded-lg bg-accent px-3 text-[13px] font-semibold text-accent-fg"
          >
            Approve
          </button>
          <button
            type="button"
            disabled={pending}
            onClick={() =>
              start(
                async () =>
                  void (await decideExtras(planId, i.id, false).then(
                    (r) => !r.ok && setError(r.error),
                  )),
              )
            }
            className={small}
          >
            Decline
          </button>
        </p>
      )}
      {error && <p className="text-sm text-danger">{error}</p>}
    </li>
  );
}

function Settings({
  planId,
  settings,
}: {
  planId: string;
  settings: PlanPeople["settings"];
}) {
  const [allowExtras, setAllowExtras] = useState(settings.allowExtras);
  const [maxExtras, setMaxExtras] = useState(Math.max(1, settings.maxExtras));
  const [capacity, setCapacity] = useState(
    settings.capacity == null ? "" : String(settings.capacity),
  );
  const [requireApproval, setRequireApproval] = useState(
    settings.requireApproval,
  );
  const [deadline, setDeadline] = useState(
    settings.deadline?.slice(0, 16) ?? "",
  );
  const [message, setMessage] = useState<{ ok: boolean; text: string } | null>(
    null,
  );
  const [pending, start] = useTransition();
  const field =
    "h-11 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent";
  return (
    <details className="rounded-xl border border-border p-3">
      <summary className="cursor-pointer text-sm font-semibold">
        RSVP settings
      </summary>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          start(async () => {
            const result = await updateRsvpSettings(planId, {
              allowExtras,
              maxExtras: allowExtras ? maxExtras : 0,
              capacity: capacity.trim() === "" ? null : Number(capacity),
              requireApproval,
              deadline: deadline || null,
            });
            setMessage(
              result.ok
                ? { ok: true, text: "Saved" }
                : { ok: false, text: result.error },
            );
          });
        }}
        className="mt-3 grid gap-3 sm:grid-cols-2"
      >
        <label className="flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={allowExtras}
            onChange={(e) => setAllowExtras(e.target.checked)}
            className="size-4"
          />
          Guests may bring others
        </label>
        <label className="flex items-center gap-2 text-sm">
          Up to
          <select
            value={maxExtras}
            disabled={!allowExtras}
            onChange={(e) => setMaxExtras(Number(e.target.value))}
            className={`${field} w-20 disabled:opacity-50`}
          >
            {[1, 2, 3, 4, 5].map((n) => (
              <option key={n} value={n}>
                +{n}
              </option>
            ))}
          </select>
          per invite
        </label>
        <label className="flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={requireApproval}
            disabled={!allowExtras}
            onChange={(e) => setRequireApproval(e.target.checked)}
            className="size-4"
          />
          I approve extra guests
        </label>
        <label className="flex items-center gap-2 text-sm">
          Capacity
          <input
            inputMode="numeric"
            value={capacity}
            onChange={(e) =>
              setCapacity(e.target.value.replace(/\D/g, "").slice(0, 4))
            }
            placeholder="No limit"
            aria-label="Capacity, you included"
            className={`${field} w-28`}
          />
          <span className="text-xs text-muted">you included</span>
        </label>
        <label className="flex flex-col gap-1 text-xs text-muted sm:col-span-2">
          Answer by (optional)
          <input
            type="datetime-local"
            value={deadline}
            onChange={(e) => setDeadline(e.target.value)}
            className={`${field} w-fit text-fg`}
          />
        </label>
        <div className="flex items-center gap-3 sm:col-span-2">
          <button
            type="submit"
            disabled={pending}
            className="h-11 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg disabled:opacity-60"
          >
            {pending ? "Saving…" : "Save settings"}
          </button>
          {message && (
            <span
              role={message.ok ? "status" : "alert"}
              className={`text-sm ${message.ok ? "text-emerald-600" : "text-danger"}`}
            >
              {message.text}
            </span>
          )}
        </div>
      </form>
    </details>
  );
}
