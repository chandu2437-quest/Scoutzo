"use server";

import { getViewerLocation } from "@/lib/location";
import { usageNames, usageSurfaces, usageTargets, type UsageEvent } from "@/lib/usage";

const baseUrl = process.env.SCOUTZO_API_URL ?? "http://localhost:5080";

/**
 * Counts one anonymous usage event (a funnel step or a click on a link out). Only values from the fixed lists are sent,
 * plus the viewer's market; no session, no address. Never throws and never blocks what the person is doing.
 */
export async function recordUsage(event: UsageEvent): Promise<void> {
  if (!(usageNames as readonly string[]).includes(event?.name) || !(usageSurfaces as readonly string[]).includes(event?.surface)) return;
  const outbound = event.name === "outbound_click";
  if (outbound && !(usageTargets as readonly string[]).includes(event.target ?? "")) return;
  try {
    const { country } = await getViewerLocation();
    await fetch(new URL("/api/analytics/events", baseUrl), {
      method: "POST",
      headers: { "Content-Type": "application/json", "X-Scoutzo-Csrf": "1" },
      body: JSON.stringify({
        name: event.name,
        surface: event.surface,
        target: outbound ? event.target : undefined,
        provider: outbound && typeof event.provider === "string" ? event.provider.slice(0, 40) : undefined,
        country,
      }),
      signal: AbortSignal.timeout(4000),
    });
  } catch {
    // Counting is best effort: the API asleep or slow must never show.
  }
}
