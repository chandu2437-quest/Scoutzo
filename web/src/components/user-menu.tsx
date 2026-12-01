"use client";

import Link from "next/link";
import { useCallback, useId, useRef, useState } from "react";
import { signOut } from "@/app/actions/auth";
import { BookmarkIcon, CalendarIcon, CompassIcon, GridIcon, HelpIcon, InfoIcon, LogOutIcon, MapPinIcon, MenuIcon, SettingsIcon, SlidersIcon, UserIcon, UtensilsIcon } from "./icons";
import { ThemePicker } from "./theme-picker";
import { useDismiss } from "./use-dismiss";

type MenuItem = { href: string; label: string; Icon: (p: { className?: string }) => React.ReactNode };

const explore: MenuItem[] = [
  { href: "/restaurants", label: "Restaurants", Icon: UtensilsIcon },
  { href: "/activities", label: "Activities", Icon: CompassIcon },
  { href: "/discover/vacation", label: "Trips", Icon: MapPinIcon },
  { href: "/browse", label: "Browse all titles", Icon: GridIcon },
  { href: "/new-and-leaving", label: "New & leaving", Icon: CalendarIcon },
];

const account: MenuItem[] = [
  { href: "/plans", label: "My plans", Icon: CalendarIcon },
  { href: "/saved", label: "Saved", Icon: BookmarkIcon },
  { href: "/account", label: "Account", Icon: UserIcon },
  { href: "/settings", label: "Settings", Icon: SettingsIcon },
  { href: "/preferences", label: "Preferences", Icon: SlidersIcon },
];

const help: MenuItem[] = [
  { href: "/help", label: "Help", Icon: HelpIcon },
  { href: "/about", label: "About Scoutzo", Icon: InfoIcon },
];

/** The header's menu button. Closes on outside click, Escape and choosing an item. */
export function UserMenu({ user }: { user: { displayName: string } | null }) {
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
          <Group heading="Explore" items={explore} onPick={close} />
          {user ? (
            <Group heading={`Signed in as ${user.displayName}`} items={account} onPick={close} separated>
              <li>
                <form action={signOut}>
                  <button type="submit" className="flex w-full items-center gap-3 rounded-lg px-3 py-2 text-left text-sm hover:bg-surface-2">
                    <LogOutIcon className="size-4 text-muted" />
                    Sign out
                  </button>
                </form>
              </li>
            </Group>
          ) : (
            <div className="mt-1 space-y-2 border-t border-border p-2 pt-3">
              <p className="px-1 text-xs text-muted">Save titles and build collections</p>
              <div className="flex gap-2">
                <Link href="/login" onClick={close} className="flex-1 rounded-lg border border-border py-2 text-center text-sm font-medium hover:border-accent">
                  Sign in
                </Link>
                <Link href="/register" onClick={close} className="flex-1 rounded-lg bg-accent py-2 text-center text-sm font-semibold text-accent-fg hover:opacity-90">
                  Join
                </Link>
              </div>
            </div>
          )}
          <ThemePicker />
          <Group items={help} onPick={close} separated />
        </nav>
      )}
    </div>
  );
}

function Group({ heading, items, onPick, separated, children }: { heading?: string; items: MenuItem[]; onPick: () => void; separated?: boolean; children?: React.ReactNode }) {
  return (
    <div className={separated ? "mt-1 border-t border-border pt-1" : undefined}>
      {heading && <p className="truncate px-3 pt-2 pb-1 text-xs text-muted">{heading}</p>}
      <ul>
        {items.map(({ href, label, Icon }) => (
          <li key={href}>
            <Link href={href} onClick={onPick} className="flex items-center gap-3 rounded-lg px-3 py-2 text-sm hover:bg-surface-2">
              <Icon className="size-4 text-muted" />
              {label}
            </Link>
          </li>
        ))}
        {children}
      </ul>
    </div>
  );
}
