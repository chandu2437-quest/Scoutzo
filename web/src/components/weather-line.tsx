import { getWeatherNow, type WeatherNow } from "@/lib/api/discovery";

/** An emoji for the provider's condition text (decorative; the words are always shown). */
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

/**
 * Home's weather line for the chosen city, and any official warnings (e.g. "Freeze Warning", "Flood Watch") shown as
 * issued, with the issuer's instructions behind "What to do". From the weather provider, cached a few minutes here and an
 * hour per area in the API. Renders nothing when there's no city or no provider.
 */
export async function WeatherLine({
  country,
  region,
  city,
  timeZone,
}: {
  country: string;
  region: string | null | undefined;
  city: string | null | undefined;
  timeZone: string | null;
}) {
  const weather = await getWeatherNow(country, region, city, timeZone);
  if (!weather || weather.temperatureC == null) return null;
  const facts = [
    `${temperature(weather.temperatureC, country)} ${weather.condition ?? ""}`.trim(),
    weather.highC != null && weather.lowC != null ? `H ${temperature(weather.highC, country)} · L ${temperature(weather.lowC, country)}` : null,
    weather.sunset ? `Sunset ${clock(weather.sunset)}` : null,
  ].filter(Boolean);

  return (
    <div className="space-y-2">
      <p className="flex flex-wrap items-center gap-x-2 gap-y-0.5 text-sm">
        <span aria-hidden="true">{icon(weather.condition, weather.isDay)}</span>
        <span>{facts.join(" · ")}</span>
        {weather.advice && weather.warnings.length === 0 && <span className="font-medium text-accent">{weather.advice}</span>}
      </p>
      {weather.warnings.length > 0 && <WeatherWarnings weather={weather} />}
    </div>
  );
}

function WeatherWarnings({ weather }: { weather: WeatherNow }) {
  return (
    <section aria-label="Weather warnings" className="space-y-2">
      {weather.warnings.map((w) => (
        <div key={`${w.event}-${w.headline}`} className="rounded-xl border border-amber-500/50 bg-amber-500/10 p-3 text-sm">
          <p className="font-semibold">
            <span aria-hidden="true">⚠️ </span>
            {w.event ?? "Weather warning"}
            {w.severity && <span className="ml-2 rounded bg-amber-500/20 px-1.5 py-0.5 text-xs font-medium">{w.severity}</span>}
          </p>
          <p className="mt-1 text-muted">{w.headline}</p>
          {(w.instruction || w.description) && (
            <details className="mt-1">
              <summary className="cursor-pointer text-xs font-medium text-accent">What to do</summary>
              {w.instruction && <p className="mt-1 whitespace-pre-line">{w.instruction}</p>}
              {w.description && <p className="mt-1 whitespace-pre-line text-muted">{w.description}</p>}
            </details>
          )}
        </div>
      ))}
      <p className="text-[11px] text-muted">
        Official warnings as issued, relayed by {weather.provider ?? "our weather provider"}. Check local authorities for updates.
      </p>
    </section>
  );
}
