"use client";

import Link from "next/link";
import { LoadError } from "./load-error";
import { SectionTag } from "./section-tag";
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
    <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
      <HomePlacesRow kind="food" fallbackTitle="Food near you" seeAll="/restaurants" country={country} />
      <HomePlacesRow kind="activity" fallbackTitle="Things to do" seeAll="/activities" country={country} />
    </div>
  );
}

/** One panel: a heading with why, one featured place, then three one-line places, and "See all" to the full page. */
function HomePlacesRow({ kind, fallbackTitle, seeAll, country }: { kind: Kind; fallbackTitle: string; seeAll: string; country: string }) {
  const ref = useRef<HTMLElement>(null);
  const [visible, setVisible] = useState(false);
  const [answer, setAnswer] = useState<HomePlacesResponse | null | "loading">("loading");
  const [attempt, setAttempt] = useState(0);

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
      const key = JSON.stringify(["home-places", kind, position, attempt]);
      const result = await cached(key, () => findHomePlaces({ kind, latitude: position?.latitude ?? null, longitude: position?.longitude ?? null }));
      if (!cancelled) setAnswer(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [visible, kind, attempt]);

  // No provider configured: the row isn't worth showing. (A failed request shows Retry below instead.)
  if (answer !== "loading" && answer !== null && !answer.available && !answer.provider) return <section ref={ref} hidden />;

  const failed = answer === null;
  const result = answer === "loading" || answer === null ? null : answer;
  // The featured spot goes to the first place with a photo, so the big tile is never an empty grey box.
  const places = result?.places ?? [];
  const featured = places.find((p) => p.place.photo) ?? places[0];
  const rest = places.filter((p) => p !== featured);
  return (
    <section ref={ref} aria-labelledby={`home-${kind}`} className="flex min-w-0 flex-col gap-3 rounded-2xl border border-border bg-surface p-4">
      <div className="flex items-center justify-between gap-3">
        <div className="flex min-w-0 items-center gap-2">
          <h2 id={`home-${kind}`} className="truncate text-base font-semibold tracking-tight">
            {result?.title ?? fallbackTitle}
          </h2>
          {/* One highlighted word instead of a sentence; the reasons stay available as its tooltip. */}
          {result && result.places.length > 0 && <SectionTag hint={result.reasons.join(" ")}>{result.tag}</SectionTag>}
        </div>
        <Link href={seeAll} className="shrink-0 text-sm text-muted hover:text-accent">
          See all →
        </Link>
      </div>

      {failed ? (
        <LoadError
          message="Places couldn't be loaded right now."
          onRetry={() => {
            setAnswer("loading");
            setAttempt((a) => a + 1);
          }}
        />
      ) : result === null ? (
        <div aria-label="Loading places" className="space-y-2">
          <div className="aspect-[16/9] animate-pulse max-h-72 rounded-xl bg-surface-2 xl:aspect-[2/1]" />
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-12 animate-pulse rounded-lg bg-surface-2" />
          ))}
        </div>
      ) : !featured ? (
        <LoadError
          message={result.note ?? "Nothing to show right now."}
          onRetry={result.near === null ? undefined : () => {
            setAnswer("loading");
            setAttempt((a) => a + 1);
          }}
        />
      ) : (
        <>
          <PlaceCard item={featured} country={country} variant="featured" />
          <ul className="-mx-1.5 space-y-0.5">
            {rest.slice(0, 3).map((item) => (
              <li key={item.place.externalId}>
                <PlaceCard item={item} country={country} variant="row" />
              </li>
            ))}
          </ul>
          {result.provider && <p className="text-[11px] text-muted">Results from {result.provider}</p>}
        </>
      )}
    </section>
  );
}

/** The position, only when the browser already allows it (never prompts); rounded to ~100 m like everywhere else. */
export async function allowedPosition(): Promise<Position | null> {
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
