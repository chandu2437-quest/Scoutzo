"use client";

import { useCallback, useId, useRef, useState } from "react";
import { useDismiss } from "./use-dismiss";

/**
 * A button whose details open in a small popover right at it (with a pointer), over the page without dimming it.
 * Closes on a click outside, Escape, or ×. `trigger` is the button's content; `triggerClassName` its look.
 */
export function Popover({
  label,
  title,
  trigger,
  triggerClassName,
  children,
}: {
  label: string;
  title: string;
  trigger: (open: boolean) => React.ReactNode;
  triggerClassName: (open: boolean) => string;
  children: React.ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLSpanElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const panelId = useId();
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);

  return (
    <span ref={rootRef} className="relative inline-flex">
      <button
        ref={buttonRef}
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        aria-label={label}
        title={label}
        onClick={() => setOpen((o) => !o)}
        className={triggerClassName(open)}
      >
        {trigger(open)}
      </button>
      {open && (
        <div
          id={panelId}
          role="dialog"
          aria-label={title}
          className="absolute top-full left-0 z-30 mt-2.5 w-[min(20rem,calc(100vw-2rem))] animate-[menu-in_120ms_ease-out] rounded-xl border border-border bg-bg text-left text-fg shadow-xl motion-reduce:animate-none"
        >
          {/* The pointer at the button. */}
          <span aria-hidden className="absolute -top-1.5 left-5 size-3 rotate-45 border-t border-l border-border bg-bg" />
          <div className="flex items-center justify-between gap-2 px-4 pt-3">
            <p className="text-sm font-semibold">{title}</p>
            <button type="button" onClick={close} aria-label="Close" className="grid size-7 place-items-center rounded-full text-base text-muted hover:bg-surface hover:text-fg">
              ×
            </button>
          </div>
          <div className="max-h-[60vh] overflow-y-auto px-4 pt-2 pb-3">{children}</div>
        </div>
      )}
    </span>
  );
}

/** A highlighted ⓘ Details button with a popover. */
export function InfoDialog({ label, title, children }: { label: string; title: string; children: React.ReactNode }) {
  return (
    <Popover
      label={label}
      title={title}
      triggerClassName={(open) =>
        `inline-flex h-7 items-center gap-1 rounded-full px-2.5 text-xs font-semibold transition ${
          open ? "bg-accent text-accent-fg" : "bg-accent/15 text-accent hover:bg-accent hover:text-accent-fg"
        }`
      }
      trigger={() => (
        <>
          <span aria-hidden className="grid size-4 place-items-center rounded-full border-[1.5px] border-current text-[10px] leading-none font-bold">
            i
          </span>
          Details
        </>
      )}
    >
      {children}
    </Popover>
  );
}
