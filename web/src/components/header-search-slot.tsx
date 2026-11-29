import { getFeatures } from "@/lib/api/context";
import { HeaderSearch } from "./header-search";

/** The header search with trips added when the flag is on (read at request time, inside Suspense). */
export async function HeaderSearchSlot() {
  const features = await getFeatures();
  return <HeaderSearch trips={features.trips} />;
}
