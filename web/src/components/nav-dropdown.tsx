"use client";

import Link from "next/link";
import { useCallback, useId, useRef, useState } from "react";
import { ChevronDown } from "./icons";
import { useDismiss } from "./use-dismiss";

export type NavDropdownItem = { label: string; href: string };

/** A category button in the header that opens a list of links (e.g. every genre). */
export function NavDropdown({ label, items, columns = 1 }: { label: string; items: NavDropdownItem[]; columns?: 1 | 2 | 3 }) {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const menuId = useId();
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);

  const grid = columns === 3 ? "w-[min(30rem,calc(100vw-2rem))] grid-cols-2 sm:grid-cols-3" : columns === 2 ? "w-72 grid-cols-2" : "w-48 grid-cols-1";

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={buttonRef}
        type="button"
        aria-expanded={open}
        aria-controls={menuId}
        onClick={() => setOpen((o) => !o)}
        className={`inline-flex items-center gap-1 rounded-full px-3 py-1.5 text-sm transition ${
          open ? "bg-surface-2 text-fg" : "text-muted hover:bg-surface hover:text-fg"
        }`}
      >
        {label}
        <ChevronDown className={`size-4 transition-transform ${open ? "rotate-180" : ""}`} />
      </button>

      {open && (
        <div
          id={menuId}
          className="absolute left-0 z-30 mt-2 animate-[menu-in_120ms_ease-out] rounded-xl border border-border bg-surface p-1.5 shadow-2xl motion-reduce:animate-none"
        >
          <ul className={`grid gap-0.5 ${grid}`}>
            {items.map((item) => (
              <li key={item.href}>
                <Link
                  href={item.href}
                  onClick={close}
                  className="block truncate rounded-lg px-3 py-2 text-sm hover:bg-surface-2 hover:text-accent"
                >
                  {item.label}
                </Link>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}
