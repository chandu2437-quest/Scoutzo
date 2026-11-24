import { getWeatherNow } from "@/lib/api/discovery";
import { WeatherAlert, WeatherBadge } from "./weather-details";

type Where = { country: string; region: string | null | undefined; city: string | null | undefined; timeZone: string | null };

/**
 * Home's weather beside the city ("☀️ 53°F ⓘ", details in a popover). From the weather provider, cached a few minutes
 * here and an hour per area in the API. Renders nothing without a city or a provider.
 */
export async function WeatherBadgeLoader({ country, region, city, timeZone }: Where) {
  if (!city) return null;
  const weather = await getWeatherNow(country, region, city, timeZone);
  if (!weather || weather.temperatureC == null) return null;
  return <WeatherBadge weather={weather} country={country} city={city} />;
}

/** Official warnings (e.g. "Freeze Warning", "Flood Watch") highlighted under the greeting; nothing when there are none. */
export async function WeatherAlertLoader({ country, region, city, timeZone }: Where) {
  if (!city) return null;
  const weather = await getWeatherNow(country, region, city, timeZone);
  if (!weather || weather.warnings.length === 0) return null;
  return <WeatherAlert weather={weather} country={country} city={city} />;
}
