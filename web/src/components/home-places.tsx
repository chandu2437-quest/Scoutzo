"use client";

import { useEffect, useRef, useState } from "react";
import { findHomePlaces, type HomePlacesResponse } from "@/app/actions/places";
import { cached, PlaceCard } from "./idea-places";

type Kind = "food" | "activity";
type Position = { latitude: number; longitude: number };

/**
 * Home's two places rows: "Food near you" and "Things to do". Each asks for its one search only when it scrolls into view
 * (so the page stays light and a visitor who never scrolls costs nothing), and keeps the answer in this tab for 10 minutes.
 * The position is used only if the browser already allows it (no prompt here; the header asks once per session).
 */
export function HomePlaces({ country }: { country: string }) {
  return (
    <div className="space-y-10">
      <HomePlacesRow kind="food" fallbackTitle="Food near you" country={country} />
      <HomePlacesRow kind="activity" fallbackTitle="Things to do" country={country} />
    </div>
  );
}

function HomePlacesRow({ kind, fallbackTitle, country }: { kind: Kind; fallbackTitle: string; country: string }) {
  const ref = useRef<HTMLElement>(null);
  const [visible, setVisible] = useState(false);
  const [answer, setAnswer] = useState<HomePlacesResponse | null | "loading">("loading");

  // Wait until the row is close to the viewport.
  useEffect(() => {
    const node = ref.current;
    if (!node) return;
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((e) => e.isIntersecting)) {
          setVisible(true);
          observer.disconnect();
        }
      },
      { rootMargin: "200px 0px" },
    );
    observer.observe(node);
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    if (!visible) return;
    let cancelled = false;
    (async () => {
      const position = await allowedPosition();
      const key = JSON.stringify(["home-places", kind, position]);
      const result = await cached(key, () => findHomePlaces({ kind, latitude: position?.latitude ?? null, longitude: position?.longitude ?? null }));
      if (!cancelled) setAnswer(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [visible, kind]);

  // No provider configured (or the request failed): the row isn't worth showing.
  if (answer !== "loading" && (answer === null || (!answer.available && !answer.provider))) return <section ref={ref} aria-hidden />;

  const result = answer === "loading" ? null : answer;
  return (
    <section ref={ref} aria-labelledby={`home-${kind}`} className="space-y-3">
      <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
        <div className="min-w-0 space-y-0.5">
          <h2 id={`home-${kind}`} className="text-lg font-semibold tracking-tight">
            {result?.title ?? fallbackTitle}
          </h2>
          {result && result.reasons.length > 0 && <p className="text-xs text-muted">{result.reasons.join(" ")}</p>}
        </div>
        {result?.provider && <p className="text-xs text-muted">Results from {result.provider}</p>}
      </div>

      {result === null ? (
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-6" aria-label="Loading places">
          {Array.from({ length: 5 }, (_, i) => (
            <li key={i} className={`h-44 animate-pulse rounded-xl bg-surface ${i >= 2 ? "hidden sm:block" : ""} ${i >= 3 ? "sm:hidden lg:block" : ""}`} />
          ))}
        </ul>
      ) : result.places.length === 0 ? (
        <p className="rounded-xl border border-border bg-surface p-4 text-sm text-muted">{result.note ?? "Nothing to show right now."}</p>
      ) : (
        <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-6">
          {result.places.slice(0, 6).map((item) => (
            <li key={item.place.externalId}>
              <PlaceCard item={item} country={country} />
            </li>
          ))}
        </ul>
      )}
    </section>
  );
}

/** The position, only when the browser already allows it (never prompts); rounded to ~100 m like everywhere else. */
async function allowedPosition(): Promise<Position | null> {
  if (!("geolocation" in navigator)) return null;
  const state = await navigator.permissions?.query({ name: "geolocation" }).then((s) => s.state).catch(() => "prompt");
  if (state !== "granted") return null;
  return new Promise((resolve) =>
    navigator.geolocation.getCurrentPosition(
      (p) => resolve({ latitude: Math.round(p.coords.latitude * 1000) / 1000, longitude: Math.round(p.coords.longitude * 1000) / 1000 }),
      () => resolve(null),
      { maximumAge: 10 * 60 * 1000, timeout: 10_000 },
    ),
  );
}
