"use client";

import { useEffect } from "react";
import { recordUsage } from "@/app/actions/usage";
import { classifyOutbound, surfaceOf, type UsageName, type UsageSurface } from "@/lib/usage";

/** Counts a funnel step on the current screen (or `surface`). Best effort; never awaited. */
export function track(name: Exclude<UsageName, "outbound_click">, surface?: UsageSurface) {
  const where = surface ?? surfaceOf(window.location.pathname);
  if (where) void recordUsage({ name, surface: where }).catch(() => {});
}

/**
 * Counts clicks on links that leave Scoutzo, for the whole app: the kind of site and its name from a fixed list
 * (`classifyOutbound`), never the address. A link can say what it is with `data-out` (and `data-out-provider`).
 */
export function UsageTracker() {
  useEffect(() => {
    const onClick = (e: MouseEvent) => {
      const link = (e.target as Element | null)?.closest?.("a[href]") as HTMLAnchorElement | null;
      if (!link) return;
      const surface = surfaceOf(window.location.pathname);
      // "Add to calendar" is our own download link, counted as its own step.
      if (surface && link.host === window.location.host && link.pathname.endsWith("/calendar")) {
        void recordUsage({ name: "calendar_added", surface }).catch(() => {});
        return;
      }
      const out = surface && classifyOutbound(link.href, window.location.host, link.dataset.out, link.dataset.outProvider);
      if (surface && out) void recordUsage({ name: "outbound_click", surface, ...out }).catch(() => {});
    };
    // Capture: counted even when a component stops the click from bubbling. Middle-clicks open a tab too.
    document.addEventListener("click", onClick, true);
    document.addEventListener("auxclick", onClick, true);
    return () => {
      document.removeEventListener("click", onClick, true);
      document.removeEventListener("auxclick", onClick, true);
    };
  }, []);
  return null;
}
