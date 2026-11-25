"use client";

import type { WeatherNow } from "@/lib/api/discovery";
import { Popover } from "./info-dialog";

/** An emoji for the provider's condition text (decorative; the words are in the details). */
function icon(condition: string | null | undefined, isDay: boolean | null | undefined): string {
  const c = (condition ?? "").toLowerCase();
  if (/thunder/.test(c)) return "⛈️";
  if (/snow|sleet|ice|blizzard/.test(c)) return "❄️";
  if (/rain|drizzle|shower/.test(c)) return "🌧️";
  if (/fog|mist|haze|smoke/.test(c)) return "🌫️";
  if (/partly/.test(c)) return isDay === false ? "☁️" : "⛅";
  if (/cloud|overcast/.test(c)) return "☁️";
  if (/sun|clear/.test(c)) return isDay === false ? "🌙" : "☀️";
  return "🌡️";
}

/** Celsius from the API; Fahrenheit in the US. */
function temperature(c: number, country: string): string {
  return country === "US" ? `${Math.round((c * 9) / 5 + 32)}°F` : `${Math.round(c)}°C`;
}

/** "17:22" → "5:22 PM". */
function clock(hhmm: string): string {
  const [h, m] = hhmm.split(":").map(Number);
  return `${h % 12 === 0 ? 12 : h % 12}:${String(m).padStart(2, "0")} ${h < 12 ? "AM" : "PM"}`;
}

/** Beside the city: "☀️ 53°F ⚠" with the details as a popover. */
export function WeatherBadge({ weather, country, city }: { weather: WeatherNow; country: string; city: string }) {
  const warned = weather.warnings.length > 0;
  return (
    <Popover
      label={`Weather in ${city}${warned ? ", with warnings" : ""}`}
      title={`Weather in ${city}`}
      triggerClassName={(open) =>
        `inline-flex h-6 items-center gap-1 rounded-full px-2 text-xs font-medium text-fg ring-1 transition ${
          open ? "bg-surface ring-accent" : "ring-border hover:ring-accent"
        }`
      }
      trigger={() => (
        <>
          <span aria-hidden="true">{icon(weather.condition, weather.isDay)}</span>
          {weather.temperatureC != null && temperature(weather.temperatureC, country)}
          {warned && (
            <span aria-hidden="true" className="text-warn">
              ⚠
            </span>
          )}
          <span aria-hidden className="grid size-3.5 place-items-center rounded-full border border-current text-[9px] leading-none font-bold text-muted">
            i
          </span>
        </>
      )}
    >
      <WeatherPanel weather={weather} country={country} />
    </Popover>
  );
}

/** Below the greeting: a highlighted line per official warning; tapping it opens the same details. */
export function WeatherAlert({ weather, country, city }: { weather: WeatherNow; country: string; city: string }) {
  const [first, ...rest] = weather.warnings;
  if (!first) return null;
  return (
    <Popover
      label={`${first.event ?? "Weather warning"} for ${city}: details`}
      title={`Weather in ${city}`}
      triggerClassName={() =>
        "inline-flex max-w-full items-center gap-1.5 rounded-lg bg-warn-bg px-2.5 py-1 text-left text-sm font-semibold text-warn ring-1 ring-warn-border transition hover:ring-2"
      }
      trigger={() => (
        <>
          <span aria-hidden="true">⚠️</span>
          <span className="truncate">
            {first.event ?? "Weather warning"}
            {rest.length > 0 && ` +${rest.length} more`}
          </span>
          <span className="shrink-0 text-xs underline underline-offset-2">What to do</span>
        </>
      )}
    >
      <WeatherPanel weather={weather} country={country} />
    </Popover>
  );
}

function WeatherPanel({ weather, country }: { weather: WeatherNow; country: string }) {
  const facts = [
    weather.highC != null && weather.lowC != null ? `High ${temperature(weather.highC, country)} · Low ${temperature(weather.lowC, country)}` : null,
    weather.sunset ? `Sunset ${clock(weather.sunset)}` : null,
  ].filter(Boolean);
  return (
    <div className="space-y-3 text-sm">
      <div>
        <p className="text-base font-semibold">
          <span aria-hidden="true">{icon(weather.condition, weather.isDay)} </span>
          {weather.temperatureC != null && temperature(weather.temperatureC, country)} {weather.condition}
        </p>
        {facts.length > 0 && <p className="text-muted">{facts.join(" · ")}</p>}
        {weather.advice && <p className="mt-1 font-medium text-accent">{weather.advice}</p>}
      </div>
      {weather.warnings.map((w) => (
        <div key={`${w.event}-${w.headline}`} className="rounded-lg border border-warn-border bg-warn-bg p-2.5">
          <p className="font-semibold text-warn">
            <span aria-hidden="true">⚠️ </span>
            {w.event ?? "Weather warning"}
            {w.severity && <span className="ml-2 rounded bg-warn/15 px-1.5 py-0.5 text-xs font-medium">{w.severity}</span>}
          </p>
          {w.headline && <p className="mt-1 text-muted">{w.headline}</p>}
          {w.instruction && (
            <>
              <p className="mt-2 text-xs font-semibold">What to do</p>
              <p className="whitespace-pre-line">{w.instruction}</p>
            </>
          )}
          {w.description && (
            <details className="mt-1">
              <summary className="cursor-pointer text-xs font-medium text-accent">Full notice</summary>
              <p className="mt-1 whitespace-pre-line text-muted">{w.description}</p>
            </details>
          )}
        </div>
      ))}
      <p className="text-[11px] text-muted">
        {weather.warnings.length > 0 ? "Official warnings as issued, relayed by " : "Weather from "}
        {weather.provider ?? "our weather provider"}
        {weather.warnings.length > 0 ? ". Check local authorities for updates." : "."}
      </p>
    </div>
  );
}
