"use client";

import Image from "next/image";
import Link from "next/link";
import { useEffect, useState } from "react";
import { findCombination, type CombinationResponse } from "@/app/actions/places";
import { cached } from "./idea-places";
import { SectionTag } from "./section-tag";

export type HomeIdea = {
  id: string;
  title: string;
  summary: string;
  occasion: string;
  /** Two short facts, e.g. "About 3 h" and "Mid-range (estimate)". Estimates only, never prices. */
  facts: string[];
  photo: string | null;
  /** True for the two-stop idea the first card plans with real places nearby. */
  planNearby: boolean;
  /** A "Plan it" link (starts planning at once) for ideas the engine can plan; otherwise the idea page. */
  href: string | null;
};

type Option = CombinationResponse["options"][number];

/**
 * "Ideas for your evening": three complete ideas, each with two facts and one action. Only the first is planned with real
 * places (one combination search, cached in this tab), so Home costs no more provider calls than one plan.
 */
export function HomeIdeas({ when, ideas, country, city }: { when: string; ideas: HomeIdea[]; country: string; city: string | null }) {
  const first = ideas.find((i) => i.planNearby) ?? null;
  const [option, setOption] = useState<Option | null | "loading">(first ? "loading" : null);

  useEffect(() => {
    if (!first) return;
    let cancelled = false;
    (async () => {
      const position = await allowedPosition();
      const startTime = nextHalfHour();
      const result = await cached(JSON.stringify(["hero", first.id, position, startTime, city]), () =>
        findCombination({
          experienceId: first.id,
          country,
          city,
          area: null,
          latitude: position?.latitude ?? null,
          longitude: position?.longitude ?? null,
          startTime,
        }),
      );
      if (!cancelled) setOption(result?.options[0] ?? null);
    })();
    return () => {
      cancelled = true;
    };
  }, [first, country, city]);

  if (ideas.length === 0) return null;

  return (
    <section aria-labelledby="home-ideas" className="space-y-2">
      <div className="flex items-center justify-between gap-3">
        <div className="flex min-w-0 items-center gap-2">
          <h2 id="home-ideas" className="truncate text-lg font-semibold tracking-tight">
            Top ideas for you
          </h2>
          <SectionTag hint="Complete ideas for this time of day; durations and costs are typical estimates">{when}</SectionTag>
        </div>
        <Link href={`/discover/${ideas[0].occasion}`} className="shrink-0 text-sm text-muted hover:text-accent">
          View all →
        </Link>
      </div>
      {/* Phones: the first two side by side (spec figure); wider screens: three columns. */}
      <ul className="grid grid-cols-2 gap-3 sm:grid-cols-3 sm:gap-4">
        {ideas.map((idea, i) => (
          <li key={idea.id} className={i >= 2 ? "hidden sm:block" : undefined}>
            <IdeaCard idea={idea} option={idea.planNearby ? option : null} />
          </li>
        ))}
      </ul>
    </section>
  );
}

function IdeaCard({ idea, option }: { idea: HomeIdea; option: Option | null | "loading" }) {
  const planned = option && option !== "loading" ? option : null;
  const stopPhoto = planned?.stops.find((s) => s.place.place.photo)?.place.place.photo;
  const photo = stopPhoto ? `/place-photo?name=${encodeURIComponent(stopPhoto.name)}` : idea.photo;

  return (
    <Link
      href={idea.href ?? `/experiences/${idea.id}?from=${encodeURIComponent(idea.occasion)}`}
      className={`group flex h-full flex-col overflow-hidden rounded-2xl border bg-surface transition hover:border-accent focus-visible:border-accent ${
        planned ? "border-accent/40" : "border-border"
      }`}
    >
      <div className="relative aspect-[16/9] bg-surface-2">
        {photo && (
          <Image
            src={photo}
            alt=""
            fill
            sizes="(min-width: 1024px) 480px, (min-width: 640px) 33vw, 80vw"
            className="object-cover transition-transform duration-300 group-hover:scale-[1.03] motion-reduce:transition-none"
          />
        )}
        {/* Only when real places were found: without a city or position this is a plain idea card. */}
        {planned && (
          <span className="absolute top-2 left-2 rounded-full bg-accent px-2.5 py-1 text-xs font-semibold text-accent-fg">Planned near you</span>
        )}
      </div>
      <div className="flex flex-1 flex-col gap-1.5 p-3 sm:p-4">
        <h3 className="text-base font-semibold leading-snug group-hover:text-accent">{idea.title}</h3>
        {idea.planNearby && option === "loading" ? (
          <div className="space-y-1.5" aria-label="Finding places">
            <div className="h-4 w-4/5 animate-pulse rounded bg-surface-2" />
            <div className="h-4 w-3/5 animate-pulse rounded bg-surface-2" />
          </div>
        ) : planned ? (
          <ol className="space-y-0.5 text-sm">
            {planned.stops.map((s) => (
              <li key={s.label + s.place.place.externalId} className="flex gap-2">
                <span className="w-[4.25rem] shrink-0 font-semibold tabular-nums">{formatClock(s.startsAt)}</span>
                <span className="min-w-0 truncate">{s.place.place.name}</span>
              </li>
            ))}
          </ol>
        ) : (
          <p className="line-clamp-2 text-base text-muted">{idea.summary}</p>
        )}
        <p className="mt-auto flex flex-wrap items-center justify-between gap-x-2 gap-y-0.5 pt-1.5 text-[13px] text-muted">
          <span>{idea.facts.join(" · ")}</span>
          {/* The whole card is the link; the words are a hint where there's room. */}
          <span className="hidden font-semibold text-accent sm:inline">{idea.href ? "Plan it →" : planned ? "Plan this →" : "See places →"}</span>
        </p>
      </div>
    </Link>
  );
}

/** The next :00 or :30 at least 20 minutes away, local "HH:mm". */
function nextHalfHour(): string {
  const d = new Date(Date.now() + 20 * 60 * 1000);
  d.setMinutes(d.getMinutes() <= 30 ? 30 : 60, 0, 0);
  return `${String(d.getHours()).padStart(2, "0")}:${String(d.getMinutes()).padStart(2, "0")}`;
}

/** "19:30" → "7:30 PM". */
function formatClock(hhmm: string): string {
  const [h, m] = hhmm.split(":").map(Number);
  return new Date(2000, 0, 1, h, m).toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit" });
}

/** The position only when the browser already allows it; Home never prompts. */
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
