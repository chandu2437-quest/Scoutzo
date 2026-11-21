"use client";

import { MapPinIcon } from "./icons";

/** Event the header's location picker listens for, so other parts of a page can open it. */
export const openLocationEvent = "scoutzo:open-location";

/** One action when we don't know the viewer's city: opens the header's location picker (GPS or a manual choice). */
export function ChooseCityButton() {
  return (
    <button
      type="button"
      onClick={() => {
        window.scrollTo({ top: 0, behavior: "smooth" });
        window.dispatchEvent(new Event(openLocationEvent));
      }}
      className="inline-flex h-11 items-center gap-2 rounded-full bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90"
    >
      <MapPinIcon className="size-4" />
      Choose your city for places near you
    </button>
  );
}
