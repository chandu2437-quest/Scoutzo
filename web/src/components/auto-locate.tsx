"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { saveLocation } from "@/app/actions/location";
import type { Market } from "@/lib/api/reference";
import { detectLocation } from "@/lib/detect-location";
import type { ViewerLocation } from "@/lib/location";

const askedKey = "scoutzo:location-asked";

/**
 * Once per browser session, on whichever page comes first: asks the browser for the visitor's location (its own
 * permission popup) so ideas, cinemas and languages fit where they are.
 *
 * - A location the visitor chose by hand is respected: never asked.
 * - Detected before: refreshed quietly if the browser still allows it (no popup), in case they've moved.
 * - Still a guess: the browser shows its popup. Blocked or dismissed: nothing else happens this session; the guess stays
 *   and the header's location button still works.
 *
 * Coordinates stay in the browser (rounded, reverse-geocoded client-side); only country/state/city go in the cookie.
 */
export function AutoLocate({ location, markets }: { location: Omit<ViewerLocation, "markets">; markets: Market[] }) {
  const router = useRouter();
  const { source, country, region, city } = location;

  useEffect(() => {
    if (source === "manual" || !("geolocation" in navigator)) return;
    try {
      if (sessionStorage.getItem(askedKey)) return;
      sessionStorage.setItem(askedKey, "1");
    } catch {
      return; // no session storage (private mode, blocked): don't risk asking on every page
    }

    let cancelled = false;
    (async () => {
      const permission = await navigator.permissions
        ?.query({ name: "geolocation" })
        .then((s) => s.state)
        .catch(() => "prompt" as const);
      if (cancelled || permission === "denied") return;
      // Detected earlier: only refresh silently; never pop up again for someone who already has a location.
      if (source === "gps" && permission !== "granted") return;

      const result = await detectLocation(markets);
      if (cancelled || !result.ok) return;
      const found = result.location;
      if (source === "gps" && found.country === country && found.region === region && found.city === city) return;
      if ((await saveLocation(found)).ok && !cancelled) router.refresh();
    })();
    return () => {
      cancelled = true;
    };
    // Runs once per page load; the session flag keeps it to once per session.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return null;
}
