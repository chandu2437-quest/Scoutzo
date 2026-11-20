"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { canonicalTimeZone, isValidTimeZone, timeZoneCookie } from "@/lib/time-zone";

/**
 * Stores the browser's time zone in a cookie (no location, just e.g. "Asia/Kolkata") and re-renders once
 * when it was missing or changed, so time-based suggestions use the viewer's local time.
 */
export function TimeZoneSync({ current }: { current: string | null }) {
  const router = useRouter();
  useEffect(() => {
    const zone = canonicalTimeZone(Intl.DateTimeFormat().resolvedOptions().timeZone);
    if (!isValidTimeZone(zone) || zone === current) return;
    document.cookie = `${timeZoneCookie}=${encodeURIComponent(zone)}; path=/; max-age=31536000; samesite=lax`;
    router.refresh();
  }, [current, router]);
  return null;
}
