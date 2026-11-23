namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>One forecast hour, in the location's local time.</summary>
/// <param name="LocalTime">"yyyy-MM-ddTHH:mm" at the location.</param>
/// <param name="ChanceOfRain">0–100.</param>
public sealed record WeatherHour(
    DateTimeOffset TimeUtc,
    string LocalTime,
    double TemperatureC,
    int ChanceOfRain,
    double WindKph,
    string Condition,
    bool IsDay);

/// <param name="Date">"yyyy-MM-dd" at the location.</param>
/// <param name="Sunrise">"HH:mm" local; null when the provider has none (polar day/night).</param>
public sealed record WeatherDay(
    string Date,
    string? Sunrise,
    string? Sunset,
    double MaxTemperatureC,
    double MinTemperatureC,
    int ChanceOfRain,
    string Condition);

/// <summary>An official warning as the provider relays it (e.g. a US National Weather Service "Flood Watch"), word for word.</summary>
/// <param name="Event">The warning's name, e.g. "Flood Watch" or "Heat Advisory".</param>
/// <param name="Severity">As issued, e.g. "Moderate", "Severe", "Extreme".</param>
/// <param name="Instruction">What the issuer advises people to do, when given.</param>
public sealed record WeatherAlert(
    string? Event,
    string Headline,
    string? Severity,
    string? Urgency,
    DateTimeOffset? EffectiveUtc,
    DateTimeOffset? ExpiresUtc,
    string? Instruction,
    string? Description);

/// <summary>A forecast as the provider reported it, with its source and retrieval time.</summary>
/// <param name="AirQualityIndex">US EPA index 1 (good) – 6 (hazardous), when given.</param>
public sealed record WeatherForecast(
    string ProviderName,
    string? Attribution,
    string? TimeZone,
    IReadOnlyList<WeatherDay> Days,
    IReadOnlyList<WeatherHour> Hours,
    IReadOnlyList<WeatherAlert> Alerts,
    int? AirQualityIndex,
    DateTimeOffset RetrievedAtUtc);

/// <summary>
/// Weather from the provider the registry picks for the country (Routing &amp; Weather spec §3, <c>IWeatherProvider</c>).
/// Null when no provider covers the country; provider failures throw.
/// </summary>
public interface IWeatherProvider
{
    /// <param name="days">1–7 forecast days from today at the location.</param>
    Task<WeatherForecast?> ForecastAsync(string country, double latitude, double longitude, int days, CancellationToken cancellationToken);
}
