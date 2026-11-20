import { getViewerLocation } from "@/lib/location";
import { MapPinIcon } from "./icons";
import { LocationPicker } from "./location-picker";

/** Server wrapper: reads the visitor's location (cookie / browser language) for the header picker. */
export async function LocationSlot() {
  const { markets, ...location } = await getViewerLocation();
  return <LocationPicker location={location} markets={markets} />;
}

export function LocationSlotFallback() {
  return (
    <span className="inline-flex h-9 shrink-0 items-center rounded-full border border-border px-2.5 text-muted/60">
      <MapPinIcon className="size-4" />
    </span>
  );
}
