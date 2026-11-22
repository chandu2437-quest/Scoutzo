"use client";

import { useEffect, useState } from "react";

export type StopPlace = {
  name: string;
  kind: string | null;
  placeId: string | null;
  mapUrl: string;
  directionsUrl: string;
  facts: {
    category: string | null;
    rating: number | null;
    ratingCount: number | null;
    priceLevel: number | null;
    latitude: number | null;
    longitude: number | null;
    address: string | null;
    openNow: boolean | null;
    websiteUrl?: string | null;
  } | null;
  distanceFromPreviousMeters: number | null;
};

const kinds: Record<string, { icon: string; label: string }> = {
  restaurant: { icon: "🍽", label: "Restaurant" },
  activity: { icon: "🎯", label: "Activity" },
  getaway: { icon: "🏖", label: "Getaway" },
};

/** The kind badge for a step: restaurant / activity / getaway / movie / idea / your own. */
export function KindBadge({
  itemType,
  kind,
}: {
  itemType: string;
  kind: string | null;
}) {
  const k =
    itemType === "title"
      ? { icon: "🎬", label: "Movie" }
      : kind && kinds[kind]
        ? kinds[kind]
        : itemType === "experience"
          ? { icon: "✦", label: "Idea" }
          : null;
  if (!k) return null;
  return (
    <span className="inline-flex items-center gap-1 rounded-full bg-accent/10 px-2 py-0.5 text-[11px] font-semibold tracking-wide text-accent uppercase">
      <span aria-hidden>{k.icon}</span>
      {k.label}
    </span>
  );
}

/** Distance in the viewer's own units: miles and feet in the US, metres and km elsewhere. */
function formatDistance(
  meters: number,
  viewerCountry: string | null | undefined,
): string {
  if (viewerCountry === "US") {
    const miles = meters / 1609.344;
    return miles < 0.1
      ? `${Math.round((meters * 3.28084) / 10) * 10} ft`
      : `${miles.toFixed(miles < 10 ? 1 : 0)} mi`;
  }
  const rounded = Math.round(meters / 10) * 10;
  return rounded < 1000
    ? `${rounded} m`
    : `${(meters / 1000).toFixed(meters < 10_000 ? 1 : 0)} km`;
}

/** "…, Gachibowli, Hyderabad, Telangana 500032, India" → "Gachibowli, Hyderabad" (the neighbourhood and city). */
function area(address: string | null | undefined): string | null {
  if (!address) return null;
  const parts = address
    .split(",")
    .map((s) => s.trim())
    .filter(Boolean);
  return parts.length >= 4
    ? parts.slice(-4, -2).join(", ")
    : parts.slice(0, 2).join(", ");
}

/** Straight-line distance (haversine), in metres. */
function distance(
  a: { latitude: number; longitude: number },
  b: { latitude: number; longitude: number },
): number {
  const rad = (d: number) => (d * Math.PI) / 180;
  const h =
    Math.sin(rad(b.latitude - a.latitude) / 2) ** 2 +
    Math.cos(rad(a.latitude)) *
      Math.cos(rad(b.latitude)) *
      Math.sin(rad(b.longitude - a.longitude) / 2) ** 2;
  return 2 * 6_371_000 * Math.asin(Math.sqrt(h));
}

/** The viewer's position only when their browser already allows it (never prompts); used here only, never sent. */
function useViewerPosition() {
  const [position, setPosition] = useState<{
    latitude: number;
    longitude: number;
  } | null>(null);
  useEffect(() => {
    let cancelled = false;
    (async () => {
      if (!("geolocation" in navigator)) return;
      const state = await navigator.permissions
        ?.query({ name: "geolocation" })
        .then((s) => s.state)
        .catch(() => "prompt");
      if (state !== "granted" || cancelled) return;
      navigator.geolocation.getCurrentPosition(
        (p) =>
          !cancelled &&
          setPosition({
            latitude: p.coords.latitude,
            longitude: p.coords.longitude,
          }),
        () => {},
        { maximumAge: 10 * 60 * 1000, timeout: 10_000 },
      );
    })();
    return () => {
      cancelled = true;
    };
  }, []);
  return position;
}

/**
 * A step's place with what it is (from the provider, live): "South Indian restaurant · ₹ · ★ 4.6 (900) · Open now", how far
 * it is (from the viewer when their browser allows location, otherwise from the previous stop), and Directions to it.
 */
export function StopPlaceDetails({
  place,
  country,
  viewerCountry,
  stepTitle,
}: {
  place: StopPlace;
  /** The place's country, for the price symbol ($ / ₹). */
  country?: string | null;
  /** The viewer's country (from their location setting), for miles vs km. */
  viewerCountry?: string | null;
  stepTitle?: string;
}) {
  const viewer = useViewerPosition();
  const f = place.facts;
  const currency = country === "US" ? "$" : "₹";
  const measured =
    viewer && f?.latitude != null && f.longitude != null
      ? distance(viewer, { latitude: f.latitude, longitude: f.longitude })
      : null;
  // Only when the viewer is plausibly nearby (a friend in another country doesn't need "14,381 km").
  const fromViewer = measured != null && measured <= 300_000 ? measured : null;
  const facts = [
    f?.category,
    f?.priceLevel ? currency.repeat(f.priceLevel) : null,
    f?.rating != null
      ? `★ ${f.rating.toFixed(1)}${f.ratingCount ? ` (${f.ratingCount >= 1000 ? `${(f.ratingCount / 1000).toFixed(1)}k` : f.ratingCount})` : ""}`
      : null,
  ].filter(Boolean);
  const away =
    fromViewer != null
      ? `${formatDistance(fromViewer, viewerCountry)} from you`
      : place.distanceFromPreviousMeters != null
        ? `${formatDistance(place.distanceFromPreviousMeters, viewerCountry)} from the previous stop`
        : null;

  const where =
    stepTitle === place.name ? (area(f?.address) ?? null) : place.name;

  return (
    <div className="flex max-w-full min-w-0 flex-wrap items-start justify-between gap-x-3 gap-y-2">
      {/* Where it is (plain text) and its facts; Directions is the one way to the map. */}
      <div className="min-w-0 flex-1 basis-48 space-y-0.5">
        {where && (
          <p className="flex min-w-0 items-center gap-1 text-sm font-medium">
            <span aria-hidden>📍</span>
            <span className="truncate" title={f?.address ?? undefined}>
              {where}
            </span>
            {f?.address && <CopyAddress address={f.address} />}
          </p>
        )}
        {(facts.length > 0 || away || f?.openNow != null) && (
          <p className="flex flex-wrap items-center gap-x-2 text-xs text-muted">
            {facts.length > 0 && <span>{facts.join(" · ")}</span>}
            {f?.openNow != null && (
              <span className={f.openNow ? "text-emerald-600" : ""}>
                {f.openNow ? "Open now" : "Closed now"}
              </span>
            )}
            {away && <span>· {away}</span>}
          </p>
        )}
      </div>
      <a
        href={place.directionsUrl}
        target="_blank"
        rel="noopener noreferrer"
        className="inline-flex h-8 shrink-0 items-center gap-1 rounded-full bg-accent px-3 text-xs font-semibold text-accent-fg transition hover:opacity-90"
        title="Turn-by-turn directions in Google Maps"
      >
        <svg
          aria-hidden
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="2.2"
          strokeLinecap="round"
          strokeLinejoin="round"
          className="size-3.5"
        >
          <path d="M3 11l19-9-9 19-2-8-8-2z" />
        </svg>
        Directions
      </a>
    </div>
  );
}

/**
 * One link beside a step's title: for a restaurant "Menu" (its own website when the provider has one, otherwise a web
 * search for the menu); for anything else "Website" when there is one. Nothing when there's no place.
 */
export function PlaceLink({ place }: { place: StopPlace | null | undefined }) {
  if (!place) return null;
  const site = place.facts?.websiteUrl ?? null;
  const restaurant = place.kind === "restaurant";
  if (!restaurant && !site) return null;
  const href =
    site ??
    `https://www.google.com/search?q=${encodeURIComponent(`${place.name} ${area(place.facts?.address) ?? ""} menu`.trim())}`;
  const label = restaurant ? "Menu" : "Website";
  return (
    <a
      href={href}
      target="_blank"
      rel="noopener noreferrer"
      title={
        restaurant
          ? site
            ? "The restaurant's website (menu)"
            : "Opens a web search for the menu"
          : "The place's own website"
      }
      className="inline-flex h-7 shrink-0 items-center gap-1 rounded-full border border-accent/50 px-2.5 text-xs font-semibold text-accent transition hover:bg-accent/10"
    >
      {restaurant ? (
        <svg
          aria-hidden
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          strokeLinejoin="round"
          className="size-3.5"
        >
          <path d="M4 4h12a4 4 0 0 1 4 4v12H8a4 4 0 0 1-4-4V4zM8 9h8M8 13h8M8 17h5" />
        </svg>
      ) : (
        <svg
          aria-hidden
          viewBox="0 0 24 24"
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
          strokeLinecap="round"
          className="size-3.5"
        >
          <circle cx="12" cy="12" r="9" />
          <path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18" />
        </svg>
      )}
      {label}
    </a>
  );
}

/** Copies the full street address (to paste into a cab app or a message). */
function CopyAddress({ address }: { address: string }) {
  const [copied, setCopied] = useState(false);
  return (
    <button
      type="button"
      onClick={async () => {
        try {
          await navigator.clipboard.writeText(address);
          setCopied(true);
          setTimeout(() => setCopied(false), 2000);
        } catch {
          // Clipboard not allowed: nothing to do.
        }
      }}
      title={copied ? "Address copied" : `Copy address: ${address}`}
      aria-label={copied ? "Address copied" : "Copy address"}
      className="inline-flex h-6 shrink-0 items-center gap-1 rounded-full px-1.5 text-[11px] font-semibold text-muted transition hover:bg-surface-2 hover:text-accent"
    >
      {copied ? (
        "✓ Copied"
      ) : (
        <>
          <svg
            aria-hidden
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeLinejoin="round"
            className="size-3.5"
          >
            <rect x="9" y="9" width="11" height="11" rx="2" />
            <path d="M5 15V5a2 2 0 0 1 2-2h10" />
          </svg>
          <span className="hidden sm:inline">Copy</span>
        </>
      )}
    </button>
  );
}
