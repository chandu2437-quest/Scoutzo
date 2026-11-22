"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { ChevronLeft, ChevronRight } from "./icons";

/**
 * A horizontal list moved with left/right arrow buttons (one visible page per click, smooth).
 * The scrollbar is hidden; touch, trackpad and keyboard scrolling still work.
 */
export function ScrollRow({ label, children, inset = false }: { label: string; children: React.ReactNode; inset?: boolean }) {
  const listRef = useRef<HTMLUListElement>(null);
  const [canPrev, setCanPrev] = useState(false);
  const [canNext, setCanNext] = useState(false);

  const update = useCallback(() => {
    const el = listRef.current;
    if (!el) return;
    setCanPrev(el.scrollLeft > 4);
    setCanNext(el.scrollLeft + el.clientWidth < el.scrollWidth - 4);
  }, []);

  useEffect(() => {
    const el = listRef.current;
    if (!el) return;
    update();
    el.addEventListener("scroll", update, { passive: true });
    const resize = new ResizeObserver(update);
    resize.observe(el);
    return () => {
      el.removeEventListener("scroll", update);
      resize.disconnect();
    };
  }, [update]);

  const scrollByPage = (direction: -1 | 1) => {
    const el = listRef.current;
    if (!el) return;
    const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    el.scrollBy({ left: direction * el.clientWidth * 0.9, behavior: reduceMotion ? "auto" : "smooth" });
  };

  return (
    <div className="group/row relative">
      <ul
        ref={listRef}
        aria-label={label}
        // Page rows bleed to the screen edges; inside a panel (`inset`) the row stays within the panel's padding.
        className={
          inset
            ? "scrollbar-none flex snap-x snap-mandatory gap-3 overflow-x-auto"
            : "scrollbar-none -mx-4 flex snap-x snap-mandatory gap-4 overflow-x-auto scroll-px-4 px-4 sm:-mx-6 sm:scroll-px-6 sm:px-6"
        }
      >
        {children}
      </ul>
      <ArrowButton direction="prev" inset={inset} visible={canPrev} onClick={() => scrollByPage(-1)} label={`Scroll ${label} left`} />
      <ArrowButton direction="next" inset={inset} visible={canNext} onClick={() => scrollByPage(1)} label={`Scroll ${label} right`} />
    </div>
  );
}

function ArrowButton({ direction, inset, visible, onClick, label }: { direction: "prev" | "next"; inset: boolean; visible: boolean; onClick: () => void; label: string }) {
  // Centred on the posters: page rows use w-36 / sm:w-40 cards; panel rows w-28 / sm:w-32, with the arrows inside the panel.
  const place = inset
    ? `top-[5.25rem] sm:top-24 ${direction === "prev" ? "left-1" : "right-1"}`
    : `top-[6.75rem] sm:top-[7.5rem] ${direction === "prev" ? "-left-2 sm:-left-4" : "-right-2 sm:-right-4"}`;
  return (
    <button
      type="button"
      onClick={onClick}
      aria-label={label}
      disabled={!visible}
      className={`absolute z-10 -translate-y-1/2 ${place}
        grid size-10 place-items-center rounded-full border border-border bg-bg/90 text-fg shadow-lg backdrop-blur transition
        hover:border-accent hover:text-accent focus-visible:outline-2 focus-visible:outline-accent
        disabled:pointer-events-none disabled:opacity-0 ${visible ? "opacity-100 sm:opacity-0 sm:group-hover/row:opacity-100 sm:focus-visible:opacity-100" : ""}`}
    >
      {direction === "prev" ? <ChevronLeft /> : <ChevronRight />}
    </button>
  );
}
