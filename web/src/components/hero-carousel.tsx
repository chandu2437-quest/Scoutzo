"use client";

import Image from "next/image";
import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { tmdbSrc } from "./poster";
import { ChevronLeft, ChevronRight } from "./icons";

export type HeroSlide = {
  id: string;
  title: string;
  /** Already formatted, e.g. ["2026", "Telugu"]. */
  meta: string[];
  /** Formatted rating, or null when the title has no votes yet. */
  rating: string | null;
  overview: string | null;
  /** A real TMDB backdrop path. */
  backdropPath: string;
};

/**
 * Featured titles that slide automatically. Pauses on hover, on keyboard focus and with the pause button,
 * and never auto-advances when the visitor prefers reduced motion. Supports arrows, dots and swipe.
 */
export function HeroCarousel({ slides, label, intervalMs = 7000 }: { slides: HeroSlide[]; label: string; intervalMs?: number }) {
  const [index, setIndex] = useState(0);
  const [hovered, setHovered] = useState(false);
  const [focused, setFocused] = useState(false);
  const [stopped, setStopped] = useState(false);
  const [reduceMotion, setReduceMotion] = useState(false);
  const touchX = useRef<number | null>(null);
  const count = slides.length;

  useEffect(() => {
    const query = window.matchMedia("(prefers-reduced-motion: reduce)");
    const sync = () => setReduceMotion(query.matches);
    sync();
    query.addEventListener("change", sync);
    return () => query.removeEventListener("change", sync);
  }, []);

  const go = useCallback((next: number) => setIndex(((next % count) + count) % count), [count]);

  const autoplay = count > 1 && !hovered && !focused && !stopped && !reduceMotion;
  useEffect(() => {
    if (!autoplay) return;
    const timer = window.setTimeout(() => go(index + 1), intervalMs);
    return () => window.clearTimeout(timer);
  }, [autoplay, index, intervalMs, go]);

  if (count === 0) return null;

  return (
    <section
      aria-roledescription="carousel"
      aria-label={label}
      className="group/hero relative isolate h-[26rem] overflow-hidden rounded-2xl border border-border bg-surface sm:h-[30rem]"
      onMouseEnter={() => setHovered(true)}
      onMouseLeave={() => setHovered(false)}
      onFocus={() => setFocused(true)}
      onBlur={(e) => {
        if (!e.currentTarget.contains(e.relatedTarget as Node | null)) setFocused(false);
      }}
      onTouchStart={(e) => (touchX.current = e.touches[0].clientX)}
      onTouchEnd={(e) => {
        if (touchX.current === null) return;
        const dx = e.changedTouches[0].clientX - touchX.current;
        touchX.current = null;
        if (Math.abs(dx) > 50) go(index + (dx < 0 ? 1 : -1));
      }}
    >
      <div
        aria-live={autoplay ? "off" : "polite"}
        className="flex h-full transition-transform duration-700 ease-out motion-reduce:transition-none"
        style={{ transform: `translateX(-${index * 100}%)` }}
      >
        {slides.map((slide, i) => (
          <Slide key={slide.id} slide={slide} active={i === index} position={i + 1} count={count} priority={i === 0} />
        ))}
      </div>

      {count > 1 && (
        <>
          <HeroArrow direction="prev" onClick={() => go(index - 1)} />
          <HeroArrow direction="next" onClick={() => go(index + 1)} />

          <div className="absolute right-4 bottom-4 flex items-center gap-3 sm:right-6 sm:bottom-6">
            <div className="flex items-center gap-1.5">
              {slides.map((slide, i) => (
                <button
                  key={slide.id}
                  type="button"
                  onClick={() => go(i)}
                  aria-label={`Show ${slide.title}`}
                  aria-current={i === index ? "true" : undefined}
                  className={`h-1.5 rounded-full transition-all ${i === index ? "w-6 bg-accent" : "w-1.5 bg-fg/40 hover:bg-fg/70"}`}
                />
              ))}
            </div>
            {!reduceMotion && (
              <button
                type="button"
                onClick={() => setStopped((s) => !s)}
                aria-label={stopped ? "Play slideshow" : "Pause slideshow"}
                className="grid size-7 place-items-center rounded-full border border-border bg-bg/70 text-[10px] text-fg hover:border-accent"
              >
                {stopped ? "▶" : "❚❚"}
              </button>
            )}
          </div>
        </>
      )}
    </section>
  );
}

function Slide({ slide, active, position, count, priority }: { slide: HeroSlide; active: boolean; position: number; count: number; priority: boolean }) {
  return (
    <div
      role="group"
      aria-roledescription="slide"
      aria-label={`${position} of ${count}: ${slide.title}`}
      aria-hidden={!active}
      inert={!active}
      className="group/slide relative h-full w-full shrink-0 overflow-hidden"
    >
      <Image
        src={tmdbSrc("backdrop", slide.backdropPath)}
        alt=""
        fill
        priority={priority}
        sizes="(min-width: 1280px) 1280px, 100vw"
        // Slow zoom-out while a slide is showing.
        className={`-z-10 object-cover object-top transition-transform duration-[8000ms] ease-out motion-reduce:transition-none ${active ? "scale-100" : "scale-110"}`}
      />
      <div aria-hidden className="absolute inset-0 -z-10 bg-linear-to-t from-bg via-bg/75 to-bg/10 sm:bg-linear-to-r sm:via-bg/65 sm:to-transparent" />

      <div
        className={`flex h-full max-w-2xl flex-col justify-end gap-3 p-6 pb-14 transition duration-700 sm:px-20 sm:pt-10 sm:pb-16 motion-reduce:transition-none ${
          active ? "translate-y-0 opacity-100" : "translate-y-4 opacity-0"
        }`}
      >
        <p className="text-xs font-semibold uppercase tracking-wider text-accent">Recently released</p>
        <h2 className="text-balance text-3xl font-semibold tracking-tight sm:text-5xl">
          {/* The link's ::after covers the whole slide, so the entire tile opens the title. */}
          <Link href={`/title/${slide.id}`} className="after:absolute after:inset-0 after:content-[''] focus-visible:outline-none">
            {slide.title}
          </Link>
        </h2>
        <p className="flex flex-wrap items-center gap-x-2 text-sm text-muted">
          {slide.meta.map((m, i) => (
            <span key={m} className="contents">
              {i > 0 && <span aria-hidden>·</span>}
              <span>{m}</span>
            </span>
          ))}
          {slide.rating && (
            <>
              <span aria-hidden>·</span>
              <span className="inline-flex items-center gap-1 text-fg">
                <span aria-hidden className="text-accent">★</span>
                {slide.rating}
              </span>
            </>
          )}
        </p>
        {slide.overview && <p className="line-clamp-3 max-w-xl text-sm text-fg/85 sm:text-base">{slide.overview}</p>}
        {/* Looks like a button; the whole tile is the link (see the title above). */}
        <span
          aria-hidden
          className="mt-2 inline-flex w-fit items-center rounded-lg bg-accent px-5 py-2.5 text-sm font-semibold text-accent-fg transition group-hover/slide:opacity-90 group-has-[:focus-visible]/slide:ring-2 group-has-[:focus-visible]/slide:ring-fg"
        >
          View details →
        </span>
      </div>
    </div>
  );
}

function HeroArrow({ direction, onClick }: { direction: "prev" | "next"; onClick: () => void }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={direction === "prev" ? "Previous title" : "Next title"}
      className={`absolute top-1/2 ${direction === "prev" ? "left-3" : "right-3"} size-11 -translate-y-1/2 hidden place-items-center rounded-full
        border border-border bg-bg/70 text-fg backdrop-blur transition hover:border-accent hover:text-accent
        sm:grid sm:opacity-0 sm:group-hover/hero:opacity-100 sm:focus-visible:opacity-100`}
    >
      {direction === "prev" ? <ChevronLeft className="size-6" /> : <ChevronRight className="size-6" />}
    </button>
  );
}
