"use client";

import Image from "next/image";
import Link from "next/link";
import { useEffect, useState } from "react";
import { findCombination, type CombinationResponse } from "@/app/actions/places";
import { cached } from "./idea-places";

type Idea = { id: string; title: string; summary: string; occasion: string };
type Option = CombinationResponse["options"][number];

/**
 * The top of Home: a greeting and one ready-made plan for now (e.g. dinner, then a movie), from real places nearby with
 * a suggested timeline. One combination search (cached in the tab); without a location it offers the idea instead.
 */
export function HomeHero({ greeting, subline, idea, country, city }: { greeting: string; subline: string; idea: Idea | null; country: string; city: string | null }) {
  const [answer, setAnswer] = useState<{ result: CombinationResponse | null } | "loading">(idea ? "loading" : { result: null });

  useEffect(() => {
    if (!idea) return;
    let cancelled = false;
    (async () => {
      const position = await allowedPosition();
      const startTime = nextHalfHour();
      const key = JSON.stringify(["hero", idea.id, position, startTime, city]);
      const result = await cached(key, () =>
        findCombination({
          experienceId: idea.id,
          country,
          city,
          area: null,
          latitude: position?.latitude ?? null,
          longitude: position?.longitude ?? null,
          startTime,
        }),
      );
      if (!cancelled) setAnswer({ result });
    })();
    return () => {
      cancelled = true;
    };
  }, [idea, country, city]);

  const option: Option | undefined = answer === "loading" ? undefined : answer.result?.options[0];
  const photoStop = option?.stops.find((s) => s.place.place.photo);

  return (
    <section aria-labelledby="right-now" className="overflow-hidden rounded-2xl bg-gradient-to-br from-accent/15 via-accent/5 to-transparent ring-1 ring-accent/20">
      <div className="grid gap-4 p-4 sm:p-5 md:grid-cols-[1.1fr_1fr] md:items-center">
        <div className="min-w-0 space-y-3">
          <div className="space-y-0.5">
            <h1 id="right-now" className="text-2xl font-semibold tracking-tight sm:text-3xl">
              {greeting}
            </h1>
            <p className="text-sm text-muted">{subline}</p>
          </div>

          {idea && (
            <div className="space-y-2">
              <p className="text-xs font-semibold uppercase tracking-wide text-accent">Right now · {idea.title}</p>
              {answer === "loading" ? (
                <div className="space-y-2" aria-label="Finding a plan">
                  <div className="h-5 w-3/4 animate-pulse rounded bg-surface-2" />
                  <div className="h-5 w-2/3 animate-pulse rounded bg-surface-2" />
                </div>
              ) : option ? (
                <ol className="space-y-1.5">
                  {option.stops.map((s) => (
                    <li key={s.label + s.place.place.externalId} className="flex items-baseline gap-2 text-sm">
                      <span className="w-[4.75rem] shrink-0 whitespace-nowrap font-semibold tabular-nums">{formatClock(s.startsAt)}</span>
                      <span className="min-w-0 truncate">
                        <span className="text-muted">{s.label}: </span>
                        <span className="font-medium">{s.place.place.name}</span>
                        {s.place.place.rating !== null && <span className="text-muted"> · ★ {s.place.place.rating.toFixed(1)}</span>}
                      </span>
                    </li>
                  ))}
                </ol>
              ) : (
                <p className="text-sm text-muted">{idea.summary} Share your location or pick an area to get a ready-made plan.</p>
              )}
              <div className="flex flex-wrap gap-2 pt-1">
                <Link
                  href={`/experiences/${idea.id}?from=${idea.occasion}`}
                  className="rounded-lg bg-accent px-4 py-2 text-sm font-semibold text-accent-fg hover:opacity-90"
                >
                  {option ? "Plan this" : "See places"}
                </Link>
                <Link href={`/discover/${idea.occasion}`} className="rounded-lg border border-border bg-bg/60 px-4 py-2 text-sm hover:border-accent">
                  Other ideas
                </Link>
              </div>
            </div>
          )}
        </div>

        <div className="relative hidden aspect-[16/10] max-h-80 w-full overflow-hidden rounded-xl bg-surface-2 md:block">
          {photoStop?.place.place.photo && (
            <Image
              src={`/place-photo?name=${encodeURIComponent(photoStop.place.place.photo.name)}`}
              alt=""
              fill
              sizes="480px"
              priority
              className="object-cover"
            />
          )}
          {photoStop && (
            <span className="absolute bottom-2 left-2 rounded-full bg-bg/85 px-2.5 py-1 text-xs font-medium backdrop-blur">
              {photoStop.place.place.name}
            </span>
          )}
        </div>
      </div>
    </section>
  );
}

/** The next :00 or :30 at least 20 minutes away, local "HH:mm". */
function nextHalfHour(): string {
  const d = new Date(Date.now() + 20 * 60 * 1000);
  const minutes = d.getMinutes() <= 30 ? 30 : 60;
  d.setMinutes(minutes, 0, 0);
  return `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;
}

/** "19:30" → "7:30 PM". */
function formatClock(hhmm: string): string {
  const [h, m] = hhmm.split(":").map(Number);
  return new Date(2000, 0, 1, h, m).toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit" });
}

async function allowedPosition(): Promise<{ latitude: number; longitude: number } | null> {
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
