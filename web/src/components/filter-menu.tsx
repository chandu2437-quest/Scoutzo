"use client";

import { useEffect, useRef, useState } from "react";

/** "Filters" with a count of what's on; its menu opens below and closes on Escape or a click elsewhere. */
export function FilterMenu({
  active,
  children,
  align = "right",
}: {
  active: number;
  children: React.ReactNode;
  /** Which edge the menu lines up with: the button's right (toolbar end) or left (row start). */
  align?: "left" | "right";
}) {
  const [open, setOpen] = useState(false);
  const ref = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const close = (e: MouseEvent | KeyboardEvent) => {
      if (e instanceof KeyboardEvent ? e.key === "Escape" : !ref.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener("mousedown", close);
    document.addEventListener("keydown", close);
    return () => {
      document.removeEventListener("mousedown", close);
      document.removeEventListener("keydown", close);
    };
  }, [open]);

  return (
    <div ref={ref} className="relative shrink-0">
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className={`inline-flex h-9 items-center gap-1.5 rounded-lg border px-2.5 text-sm ${active > 0 || open ? "border-accent text-accent" : "border-border hover:border-accent"}`}
      >
        <svg aria-hidden viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" className="size-4">
          <path d="M4 6h16M7 12h10M10 18h4" />
        </svg>
        <span className="hidden sm:inline">Filters</span>
        {active > 0 && <span className="rounded-full bg-accent px-1.5 text-[11px] font-semibold text-accent-fg">{active}</span>}
      </button>
      {open && (
        <div
          role="group"
          aria-label="Filters"
          className={`absolute top-full z-20 mt-1.5 flex w-[min(18rem,calc(100vw-2rem))] flex-wrap gap-1.5 rounded-xl border border-border bg-bg p-3 shadow-lg ${align === "right" ? "right-0" : "left-0"}`}
        >
          {children}
        </div>
      )}
    </div>
  );
}
