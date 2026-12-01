"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { browsePlaces, type BrowsePlacesResponse } from "@/app/actions/places";
import { allowedPosition } from "./home-places";
import { cached, PlaceCard } from "./idea-places";
import { LoadError } from "./load-error";
import { ExternalIcon } from "@/components/icons";

/** How many cinemas the panel lists before "See all". */
const shown = 6;

/**
 * "Cinemas near you" on a movie that's in cinemas: real cinemas from the places provider (the Activities page's Cinemas
 * kind), near the viewer when the browser already allows location, otherwise in their city. Scoutzo has no showtimes feed
 * yet (provider spec v1.1: none is licensed), so the panel never implies this movie plays at a cinema, never lists times
 * or ticket prices, and says so with a web search for showtimes. Loads only when scrolled into view; tab-cached.
 */
export function CinemasNearby({
  movieTitle,
  country,
  showtimesSearch,
}: {
  movieTitle: string;
  country: string;
  /** A web search for this movie's showtimes in the viewer's city. */
  showtimesSearch: string;
}) {
  const ref = useRef<HTMLElement>(null);
  const [visible, setVisible] = useState(false);
  const [answer, setAnswer] = useState<BrowsePlacesResponse | null | "loading">("loading");
  const [attempt, setAttempt] = useState(0);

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
      const key = JSON.stringify(["cinemas-nearby", position, attempt]);
      const result = await cached(key, () =>
        browsePlaces({
          category: "activities",
          kind: "movies",
          area: null,
          latitude: position?.latitude ?? null,
          longitude: position?.longitude ?? null,
        }),
      );
      if (!cancelled) setAnswer(result);
    })();
    return () => {
      cancelled = true;
    };
  }, [visible, attempt]);

  // No places provider at all: nothing worth showing (the status action above still offers a showtimes search).
  if (answer !== "loading" && answer !== null && !answer.available) return <section ref={ref} hidden />;

  const retry = () => {
    setAnswer("loading");
    setAttempt((a) => a + 1);
  };
  const result = answer === "loading" || answer === null ? null : answer;
  const cinemas = result?.places.slice(0, shown) ?? [];

  return (
    <section ref={ref} aria-labelledby="cinemas-nearby" className="flex min-w-0 flex-col gap-3 rounded-2xl border border-border bg-surface p-4">
      <div className="flex items-center justify-between gap-3">
        <h2 id="cinemas-nearby" className="truncate text-base font-semibold tracking-tight">
          Cinemas {result?.near ?? "near you"}
        </h2>
        <Link href="/activities?q=movies" className="shrink-0 text-sm text-muted hover:text-accent">
          See all →
        </Link>
      </div>

      {/* Said up front, so a list of cinemas is never read as "showing at these cinemas". */}
      <p className="text-sm text-muted">
        Showtimes and ticket prices for {movieTitle} aren&apos;t connected yet, so check with the cinema before you go.{" "}
        <a href={showtimesSearch} target="_blank" rel="noopener noreferrer" className="font-medium text-accent hover:underline">
          Search showtimes <ExternalIcon />
        </a>
      </p>

      {answer === null ? (
        <LoadError message="Cinemas couldn't be loaded right now." onRetry={retry} />
      ) : result === null ? (
        <div aria-label="Loading cinemas" className="space-y-2">
          {[0, 1, 2].map((i) => (
            <div key={i} className="h-12 animate-pulse rounded-lg bg-surface-2" />
          ))}
        </div>
      ) : cinemas.length === 0 ? (
        <LoadError message={result.note ?? "No cinemas found nearby."} onRetry={result.near === null ? undefined : retry} />
      ) : (
        <>
          <ul className="-mx-1.5 grid grid-cols-1 gap-0.5 md:grid-cols-2">
            {cinemas.map((item) => (
              <li key={item.place.externalId} className="min-w-0">
                <PlaceCard item={item} country={country} variant="row" />
              </li>
            ))}
          </ul>
          {result.provider && <p className="text-[11px] text-muted">Cinemas from {result.provider}</p>}
        </>
      )}
    </section>
  );
}
