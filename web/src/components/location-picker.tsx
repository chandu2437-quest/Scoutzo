"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useId, useRef, useState, useTransition } from "react";
import { saveLocation } from "@/app/actions/location";
import type { Market } from "@/lib/api/reference";
import { detectLocation } from "@/lib/detect-location";
import { languageName } from "@/lib/languages";
import type { ViewerLocation } from "@/lib/location";
import type { SavedLocation } from "@/lib/region-language";
import { openLocationEvent } from "./choose-city-button";
import { CrosshairIcon, MapPinIcon } from "./icons";
import { useDismiss } from "./use-dismiss";

type Props = { location: Omit<ViewerLocation, "markets">; markets: Market[] };

/** Header button showing the visitor's location and first language, with GPS detection and a manual choice. */
export function LocationPicker({ location, markets }: Props) {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const panelId = useId();
  const close = useCallback(() => setOpen(false), []);
  useDismiss(open, close, rootRef, buttonRef);
  // Other parts of the page (e.g. Home's "Choose your city") can open this picker.
  useEffect(() => {
    const show = () => setOpen(true);
    window.addEventListener(openLocationEvent, show);
    return () => window.removeEventListener(openLocationEvent, show);
  }, []);

  const place = location.city ?? location.countryName;
  return (
    <div ref={rootRef} className="relative shrink-0">
      <button
        ref={buttonRef}
        type="button"
        aria-expanded={open}
        aria-controls={panelId}
        onClick={() => setOpen((o) => !o)}
        title={`${describe(location)} · ${location.languageName} first`}
        className={`inline-flex h-9 items-center gap-1.5 rounded-full border px-2.5 text-sm transition ${
          open ? "border-accent text-fg" : "border-border text-muted hover:border-accent hover:text-fg"
        }`}
      >
        <MapPinIcon className={`size-4 ${location.source === "gps" || location.source === "manual" ? "text-accent" : ""}`} />
        <span className="hidden max-w-32 truncate lg:inline">{place}</span>
        <span className="hidden text-xs text-muted sm:inline">· {location.languageName}</span>
        <span className="sr-only">Location: {describe(location)}. Change location</span>
      </button>

      {open && (
        <div
          id={panelId}
          className="fixed inset-x-4 top-16 z-30 animate-[menu-in_120ms_ease-out] rounded-xl border border-border bg-surface p-4 shadow-2xl motion-reduce:animate-none md:absolute md:inset-x-auto md:top-auto md:left-0 md:mt-2 md:w-80"
        >
          <LocationForm location={location} markets={markets} onDone={close} />
        </div>
      )}
    </div>
  );
}

export function describe(location: Pick<ViewerLocation, "city" | "regionName" | "countryName" | "source">): string {
  const parts = [location.city, location.regionName, location.countryName].filter(Boolean);
  const unique = parts.filter((p, i) => parts.indexOf(p) === i);
  return unique.join(", ") + (location.source === "browser" || location.source === "default" ? " (guessed)" : "");
}

/** GPS button plus a manual country/language choice. Also used by the home page's first-visit prompt. */
export function LocationForm({ location, markets, onDone }: Props & { onDone?: () => void }) {
  const router = useRouter();
  const [pending, startTransition] = useTransition();
  const [detecting, setDetecting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [country, setCountry] = useState(location.country);
  const countryLanguages = markets.find((m) => m.country === country)?.languages ?? [];
  const [language, setLanguage] = useState(location.language);
  const languageValue = countryLanguages.includes(language) ? language : (countryLanguages[0] ?? "");

  const save = (value: SavedLocation) =>
    startTransition(async () => {
      const result = await saveLocation(value);
      if (!result.ok) {
        setError(result.error);
        return;
      }
      setError(null);
      onDone?.();
      router.refresh();
    });

  const useGps = async () => {
    setError(null);
    setDetecting(true);
    const result = await detectLocation(markets);
    setDetecting(false);
    if (result.ok) save(result.location);
    else setError(result.error);
  };

  const busy = pending || detecting;
  return (
    <div className="space-y-4 text-sm">
      <div>
        <p className="font-medium">Your location</p>
        <p className="mt-0.5 text-muted">
          {describe(location)} · {location.languageName} shown first
        </p>
      </div>

      <button
        type="button"
        onClick={useGps}
        disabled={busy}
        className="flex w-full items-center justify-center gap-2 rounded-lg bg-accent px-4 py-2.5 font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60"
      >
        <CrosshairIcon className="size-4" />
        {detecting ? "Finding you…" : pending ? "Saving…" : "Use my current location"}
      </button>

      {error && (
        <p role="alert" className="rounded-lg bg-danger/10 px-3 py-2 text-danger">
          {error}
        </p>
      )}

      <form
        className="space-y-3 border-t border-border pt-4"
        onSubmit={(e) => {
          e.preventDefault();
          save({ country, language: languageValue, source: "manual" });
        }}
      >
        <p className="text-xs font-medium text-muted">Or choose</p>
        <div className="grid grid-cols-2 gap-2">
          <label className="space-y-1">
            <span className="text-xs text-muted">Country</span>
            <select
              value={country}
              onChange={(e) => setCountry(e.target.value)}
              className="h-9 w-full rounded-lg border border-border bg-bg px-2 outline-none focus:border-accent"
            >
              {markets.map((m) => (
                <option key={m.country} value={m.country}>
                  {m.name}
                </option>
              ))}
            </select>
          </label>
          <label className="space-y-1">
            <span className="text-xs text-muted">Show first</span>
            <select
              value={languageValue}
              onChange={(e) => setLanguage(e.target.value)}
              className="h-9 w-full rounded-lg border border-border bg-bg px-2 outline-none focus:border-accent"
            >
              {countryLanguages.map((code) => (
                <option key={code} value={code}>
                  {languageName(code)}
                </option>
              ))}
            </select>
          </label>
        </div>
        <button
          type="submit"
          disabled={busy}
          className="w-full rounded-lg border border-border px-4 py-2 font-medium hover:border-accent disabled:opacity-60"
        >
          Save
        </button>
      </form>

      <p className="text-xs leading-relaxed text-muted">
        Your position is used once to find your country, state and city, and is never stored. The lookup is done by
        BigDataCloud.
      </p>
    </div>
  );
}
