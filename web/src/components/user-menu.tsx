"use client";

import Link from "next/link";
import { useCallback, useId, useRef, useState } from "react";
import { CalendarIcon, GridIcon, HelpIcon, MenuIcon, SettingsIcon, SlidersIcon, UserIcon } from "./icons";
import { useDismiss } from "./use-dismiss";

const groups = [
  {
    heading: "Explore",
    items: [
      { href: "/browse", label: "Browse all titles", Icon: GridIcon },
      { href: "/new-and-leaving", label: "New & leaving", Icon: CalendarIcon },
    ],
  },
  {
    heading: "Signed in as Demo user",
    items: [
      { href: "/account", label: "Account", Icon: UserIcon },
      { href: "/settings", label: "Settings", Icon: SettingsIcon },
      { href: "/preferences", label: "Preferences", Icon: SlidersIcon },
      { href: "/help", label: "Help", Icon: HelpIcon },
    ],
  },
] as const;

/** The header's menu button. Closes on outside click, Escape and choosing an item. */
export function UserMenu() {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const menuId = useId();

  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);

  return (
    <div ref={rootRef} className="relative ml-auto shrink-0 md:ml-0">
      <button
        ref={buttonRef}
        type="button"
        aria-label="Menu"
        aria-expanded={open}
        aria-controls={menuId}
        onClick={() => setOpen((o) => !o)}
        className={`grid size-9 place-items-center rounded-full border transition ${
          open ? "border-accent text-accent" : "border-border text-muted hover:border-accent hover:text-fg"
        }`}
      >
        <MenuIcon />
      </button>

      {open && (
        <nav
          id={menuId}
          aria-label="Main menu"
          className="absolute right-0 z-30 mt-2 w-56 origin-top-right animate-[menu-in_120ms_ease-out] overflow-hidden rounded-xl border border-border bg-surface p-1.5 shadow-2xl motion-reduce:animate-none"
        >
          {groups.map((group, g) => (
            <div key={group.heading} className={g > 0 ? "mt-1 border-t border-border pt-1" : undefined}>
              <p className="px-3 pt-2 pb-1 text-xs text-muted">{group.heading}</p>
              <ul>
                {group.items.map(({ href, label, Icon }) => (
                  <li key={href}>
                    <Link
                      href={href}
                      onClick={close}
                      className="flex items-center gap-3 rounded-lg px-3 py-2 text-sm hover:bg-surface-2"
                    >
                      <Icon className="size-4 text-muted" />
                      {label}
                    </Link>
                  </li>
                ))}
              </ul>
            </div>
          ))}
        </nav>
      )}
    </div>
  );
}
