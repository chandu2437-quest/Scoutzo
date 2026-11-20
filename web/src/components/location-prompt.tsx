"use client";

import { useState } from "react";
import type { Market } from "@/lib/api/reference";
import type { ViewerLocation } from "@/lib/location";
import { MapPinIcon } from "./icons";
import { LocationForm } from "./location-picker";

/** First-visit offer on the home page to personalise by location. Shown only while the location is a guess. */
export function LocationPrompt({ location, markets }: { location: Omit<ViewerLocation, "markets">; markets: Market[] }) {
  const [expanded, setExpanded] = useState(false);

  return (
    <section aria-label="Personalise by location" className="rounded-xl border border-accent/40 bg-accent/5 p-4 sm:p-5">
      <div className="flex flex-wrap items-center gap-3">
        <MapPinIcon className="size-5 shrink-0 text-accent" />
        <p className="min-w-0 flex-1 text-sm">
          <span className="font-medium">See what&apos;s playing and popular where you are.</span>{" "}
          <span className="text-muted">
            Right now we&apos;re guessing {location.countryName}, with {location.languageName} first.
          </span>
        </p>
        {!expanded && (
          <button
            type="button"
            onClick={() => setExpanded(true)}
            className="rounded-lg bg-accent px-4 py-2 text-sm font-semibold text-accent-fg hover:opacity-90"
          >
            Set my location
          </button>
        )}
      </div>
      {expanded && (
        <div className="mt-4 max-w-sm">
          <LocationForm location={location} markets={markets} />
        </div>
      )}
    </section>
  );
}
