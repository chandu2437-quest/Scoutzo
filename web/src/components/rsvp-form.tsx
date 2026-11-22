"use client";

import { useState, useTransition } from "react";
import { respondToInvite, type InviteView } from "@/app/actions/rsvp";

const choices = [
  { value: "going", label: "Going", icon: "✓" },
  { value: "maybe", label: "Maybe", icon: "?" },
  { value: "declined", label: "Can't make it", icon: "×" },
] as const;

/**
 * The guest's answer (spec v4 §24): Going / Maybe / Can't make it, their name, extra guests when the organizer allows
 * them, and a note only the organizer sees. Saved answers can be changed until the deadline.
 */
export function RsvpForm({
  token,
  invite,
}: {
  token: string;
  invite: InviteView;
}) {
  const [view, setView] = useState(invite);
  const answered = view.status !== "pending";
  const [editing, setEditing] = useState(!answered);
  const [status, setStatus] = useState<"going" | "maybe" | "declined" | null>(
    answered ? (view.status as "going" | "maybe" | "declined") : null,
  );
  const [name, setName] = useState(view.responseName ?? view.invitedAs);
  const [extras, setExtras] = useState(view.extrasRequested);
  const [note, setNote] = useState(view.note ?? "");
  const [error, setError] = useState<string | null>(null);
  const [pending, start] = useTransition();
  const deadline = view.deadline
    ? new Date(view.deadline).toLocaleString("en-IN", {
        day: "numeric",
        month: "short",
        hour: "numeric",
        minute: "2-digit",
      })
    : null;

  if (view.closed) {
    return (
      <div className="rounded-2xl border border-border bg-surface p-4 text-sm sm:p-5">
        <p className="font-semibold">
          Answers are closed{deadline ? ` (since ${deadline})` : ""}.
        </p>
        <p className="text-muted">
          {answered
            ? `Your answer: ${choices.find((c) => c.value === view.status)?.label}.`
            : "You didn't answer."}{" "}
          Contact the organizer to change it.
        </p>
      </div>
    );
  }

  if (!editing) {
    const choice = choices.find((c) => c.value === view.status);
    return (
      <div
        role="status"
        className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-accent/40 bg-accent/10 p-4 sm:p-5"
      >
        <div>
          <p className="font-semibold">
            ✓ Response saved: {choice?.label}
            {view.status === "going" &&
              view.extrasRequested > 0 &&
              ` +${view.extrasRequested}`}
          </p>
          {view.status === "going" &&
            view.extrasRequested > view.extrasApproved && (
              <p className="text-sm text-muted">
                Your extra guests are waiting for the organizer&apos;s OK.
              </p>
            )}
          {deadline && (
            <p className="text-sm text-muted">
              You can change it until {deadline}.
            </p>
          )}
        </div>
        <button
          type="button"
          onClick={() => setEditing(true)}
          className="h-11 rounded-lg border border-border px-4 text-sm font-semibold hover:border-accent"
        >
          Edit response
        </button>
      </div>
    );
  }

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        if (!status) return setError("Choose Going, Maybe or Can't make it.");
        start(async () => {
          setError(null);
          const result = await respondToInvite(token, {
            status,
            name,
            extras: status === "declined" ? 0 : extras,
            note,
          });
          if (!result.ok) return setError(result.error);
          setView(result.data);
          setEditing(false);
        });
      }}
      className="space-y-4 rounded-2xl border border-border bg-surface p-4 sm:p-5"
    >
      <fieldset>
        <legend className="mb-2 text-lg font-semibold">Are you coming?</legend>
        <div className="grid grid-cols-3 gap-2">
          {choices.map((c) => (
            <label
              key={c.value}
              className={`flex h-14 cursor-pointer flex-col items-center justify-center rounded-xl border text-sm font-semibold transition ${
                status === c.value
                  ? "border-accent bg-accent text-accent-fg"
                  : "border-border hover:border-accent"
              }`}
            >
              <input
                type="radio"
                name="status"
                value={c.value}
                checked={status === c.value}
                onChange={() => setStatus(c.value)}
                className="sr-only"
              />
              <span aria-hidden>{c.icon}</span>
              {c.label}
            </label>
          ))}
        </div>
      </fieldset>

      <label className="block space-y-1 text-sm">
        <span className="font-medium">Your name</span>
        <input
          value={name}
          onChange={(e) => setName(e.target.value)}
          maxLength={80}
          required
          className="h-12 w-full rounded-lg border border-border bg-bg px-3 text-base outline-none focus:border-accent"
        />
      </label>

      {view.allowExtras && status !== "declined" && (
        <fieldset className="space-y-1">
          <legend className="text-sm font-medium">Bringing anyone?</legend>
          <div className="flex flex-wrap gap-1.5">
            {Array.from({ length: view.maxExtras + 1 }, (_, n) => (
              <label
                key={n}
                className={`inline-flex h-11 cursor-pointer items-center rounded-full border px-4 text-sm ${extras === n ? "border-accent bg-accent/10 font-semibold text-accent" : "border-border"}`}
              >
                <input
                  type="radio"
                  name="extras"
                  checked={extras === n}
                  onChange={() => setExtras(n)}
                  className="sr-only"
                />
                {n === 0 ? "Just me" : `+${n}`}
              </label>
            ))}
          </div>
          {view.requireApproval && (
            <p className="text-xs text-muted">
              The organizer approves extra guests.
            </p>
          )}
        </fieldset>
      )}

      <label className="block space-y-1 text-sm">
        <span className="font-medium">Note for the organizer (optional)</span>
        <textarea
          value={note}
          onChange={(e) => setNote(e.target.value)}
          maxLength={500}
          rows={2}
          placeholder="e.g. vegetarian, arriving a bit late"
          className="w-full rounded-lg border border-border bg-bg px-3 py-2 text-sm outline-none focus:border-accent"
        />
        <span className="text-xs text-muted">
          Only the organizer sees this.
        </span>
      </label>

      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
      <div className="flex flex-wrap items-center gap-3">
        <button
          type="submit"
          disabled={pending}
          className="h-12 rounded-xl bg-accent px-6 text-sm font-semibold text-accent-fg disabled:opacity-60"
        >
          {pending ? "Saving…" : "Send my answer"}
        </button>
        {view.spotsLeft != null && (
          <span className="text-xs text-muted">
            {view.spotsLeft === 0
              ? "The plan is full; you can still answer Maybe."
              : `${view.spotsLeft} ${view.spotsLeft === 1 ? "spot" : "spots"} left`}
          </span>
        )}
        {deadline && (
          <span className="text-xs text-muted">Answer by {deadline}</span>
        )}
      </div>
    </form>
  );
}
