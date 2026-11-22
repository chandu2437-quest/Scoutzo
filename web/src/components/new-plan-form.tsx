"use client";

import Image from "next/image";
import { useActionState, useEffect, useRef, useState } from "react";
import {
  planSuggestions,
  type Suggestion,
  type Suggestions,
} from "@/app/actions/plan-suggest";
import { createPlanForm, type PlanPick } from "@/app/actions/plans";
import { isTmdbPath, tmdbSrc } from "./poster";

export type PlanDraft = {
  title?: string;
  startDate?: string;
  startTime?: string;
  picks?: PlanPick[];
};

const compact =
  "h-9 rounded-lg border border-border bg-bg px-2.5 text-sm outline-none focus:border-accent";

/** The position only when the browser already allows it (never prompts). */
async function allowedPosition(): Promise<{
  latitude: number;
  longitude: number;
} | null> {
  if (!("geolocation" in navigator)) return null;
  const state = await navigator.permissions
    ?.query({ name: "geolocation" })
    .then((s) => s.state)
    .catch(() => "prompt");
  if (state !== "granted") return null;
  return new Promise((resolve) =>
    navigator.geolocation.getCurrentPosition(
      (p) =>
        resolve({ latitude: p.coords.latitude, longitude: p.coords.longitude }),
      () => resolve(null),
      { maximumAge: 10 * 60 * 1000, timeout: 10_000 },
    ),
  );
}

function key(s: Suggestion | PlanPick): string {
  return s.type === "title" ? `t:${s.id}` : `p:${s.placeId}`;
}

/**
 * "+ New plan": what the plan is, when (a compact date and time), and, as they type, real options to pick from: restaurants
 * nearby for food words (their favourite cuisine when they haven't named one), movies in cinemas and on streaming, or that
 * kind of activity. Picks become the itinerary. Signed out, saving asks them to sign in and keeps their answers and picks.
 */
export function NewPlanForm({
  initialOpen = false,
  draft = {},
  signedIn = true,
}: {
  initialOpen?: boolean;
  /** Answers carried through sign-in, so nothing is typed twice. */
  draft?: PlanDraft;
  signedIn?: boolean;
}) {
  const [open, setOpen] = useState(initialOpen);
  const [state, action, pending] = useActionState(createPlanForm, {});
  const [title, setTitle] = useState(draft.title ?? "");
  const [picks, setPicks] = useState<PlanPick[]>(draft.picks ?? []);
  const [suggestions, setSuggestions] = useState<Suggestions | "loading">(null);
  const asked = useRef<string>("");

  // Suggest as they type (after a short pause), and only for words that clearly mean food, a movie or an activity.
  useEffect(() => {
    const text = title.trim();
    if (text.length < 3 || text === asked.current) return;
    const timer = setTimeout(async () => {
      asked.current = text;
      setSuggestions("loading");
      const position = await allowedPosition();
      const result = await planSuggestions(text, position);
      if (asked.current === text) setSuggestions(result);
    }, 600);
    return () => clearTimeout(timer);
  }, [title]);

  const toggle = (s: Suggestion) => {
    const pick: PlanPick =
      s.type === "title"
        ? { type: "title", id: s.id, name: s.name }
        : { type: "place", placeId: s.placeId, name: s.name, kind: s.kind };
    setPicks((list) =>
      list.some((p) => key(p) === key(s))
        ? list.filter((p) => key(p) !== key(s))
        : [...list, pick].slice(0, 5),
    );
  };

  if (!open) {
    return (
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="inline-flex h-11 w-fit items-center gap-2 self-start rounded-xl bg-accent px-5 text-sm font-semibold text-accent-fg shadow-sm hover:opacity-90"
      >
        <span aria-hidden className="text-lg leading-none">
          +
        </span>{" "}
        New plan
      </button>
    );
  }

  const shown = suggestions !== "loading" ? suggestions : null;
  return (
    <form
      action={action}
      className="space-y-3 rounded-2xl border border-accent/40 bg-surface p-4 sm:p-5"
    >
      <div className="flex items-center justify-between gap-3">
        <h2 className="text-base font-semibold">New plan</h2>
        <button
          type="button"
          onClick={() => setOpen(false)}
          aria-label="Close"
          className="grid size-8 place-items-center rounded-full text-muted hover:bg-surface-2"
        >
          ×
        </button>
      </div>

      <input
        name="title"
        autoFocus
        value={title}
        onChange={(e) => setTitle(e.target.value)}
        maxLength={120}
        placeholder="What's the plan? e.g. Dinner, movie night"
        aria-label="What's the plan?"
        className="h-11 w-full rounded-lg border border-border bg-bg px-3 text-base outline-none focus:border-accent"
      />
      <div className="flex flex-wrap items-center gap-2">
        <input
          type="date"
          name="startDate"
          defaultValue={draft.startDate}
          aria-label="Date"
          className={`${compact} w-auto`}
        />
        <input
          type="time"
          name="startTime"
          defaultValue={draft.startTime}
          aria-label="Start time"
          className={`${compact} w-auto`}
        />
        <span className="text-xs text-muted">Optional</span>
      </div>

      {/* Suggestions for what they typed; tap to add to the plan. */}
      {suggestions === "loading" ? (
        <p className="text-sm text-muted">Finding options…</p>
      ) : (
        shown &&
        shown.items.length > 0 && (
          <div className="space-y-2">
            <p className="text-sm font-semibold">
              {shown.heading}
              {shown.reason && (
                <span className="ml-2 text-xs font-normal text-muted">
                  {shown.reason}
                </span>
              )}
            </p>
            <ul className="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1 [scrollbar-width:none]">
              {shown.items.map((s) => {
                const picked = picks.some((p) => key(p) === key(s));
                return (
                  <li key={key(s)} className="w-36 shrink-0">
                    <button
                      type="button"
                      aria-pressed={picked}
                      onClick={() => toggle(s)}
                      className={`block w-full overflow-hidden rounded-xl border text-left transition ${picked ? "border-accent ring-2 ring-accent" : "border-border hover:border-accent"}`}
                    >
                      <span
                        className={`relative block bg-surface-2 ${s.type === "title" ? "aspect-[2/3]" : "aspect-[4/3]"}`}
                      >
                        {s.type === "title"
                          ? isTmdbPath(s.posterPath) && (
                              <Image
                                src={tmdbSrc("poster", s.posterPath)}
                                alt=""
                                fill
                                sizes="144px"
                                className="object-cover"
                              />
                            )
                          : s.photoName && (
                              <Image
                                src={`/place-photo?name=${encodeURIComponent(s.photoName)}`}
                                alt=""
                                fill
                                sizes="144px"
                                className="object-cover"
                              />
                            )}
                        <span
                          className={`absolute top-1.5 right-1.5 grid size-6 place-items-center rounded-full text-xs font-bold ${picked ? "bg-accent text-accent-fg" : "bg-bg/85"}`}
                        >
                          {picked ? "✓" : "+"}
                        </span>
                      </span>
                      <span className="block p-2">
                        <span className="block truncate text-[13px] font-semibold">
                          {s.name}
                        </span>
                        {s.note && (
                          <span className="block truncate text-[11px] text-muted">
                            {s.note}
                          </span>
                        )}
                      </span>
                    </button>
                  </li>
                );
              })}
            </ul>
          </div>
        )
      )}

      {picks.length > 0 && (
        <p className="flex flex-wrap items-center gap-1.5 text-sm">
          <span className="text-muted">In this plan:</span>
          {picks.map((p) => (
            <span
              key={key(p)}
              className="inline-flex h-7 items-center gap-1 rounded-full bg-accent/10 pl-2.5 pr-1 text-[13px] text-accent"
            >
              {p.name}
              <button
                type="button"
                onClick={() =>
                  setPicks((list) => list.filter((x) => key(x) !== key(p)))
                }
                aria-label={`Remove ${p.name}`}
                className="grid size-5 place-items-center rounded-full text-xs hover:bg-accent/20"
              >
                ×
              </button>
            </span>
          ))}
        </p>
      )}
      <input type="hidden" name="picks" value={JSON.stringify(picks)} />

      <div className="flex flex-wrap items-center gap-3">
        <button
          type="submit"
          disabled={pending}
          className="h-10 rounded-lg bg-accent px-5 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60"
        >
          {pending ? "Creating…" : "Create plan"}
        </button>
        <span className="text-xs text-muted">
          {signedIn
            ? "You can add more places, movies and friends next."
            : "Free. We'll ask you to sign in or create an account when you save."}
        </span>
      </div>
      {state.error && (
        <p role="alert" className="text-sm text-danger">
          {state.error}
        </p>
      )}
    </form>
  );
}
