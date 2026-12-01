using System.Globalization;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>The weather line of a reminder email. <paramref name="HeadsUp"/>: rain is likely or an official warning is in effect.</summary>
internal sealed record PlanWeatherNote(string Text, bool HeadsUp);

/// <summary>
/// The forecast for a plan's hours at its first place, for reminder emails (spec V3: weather re-checked the day before
/// and 2 hours before). Only what the provider reports, with its name; official warnings word for word. Pure functions.
/// </summary>
internal static class PlanWeather
{
    /// <summary>From this chance of rain the line becomes a heads-up (the same threshold as composed plans).</summary>
    public const int RainLikelyPercent = 60;

    /// <summary>A plan with no end is taken to last this long; one with no times, from 9 am for 12 hours.</summary>
    private static readonly TimeSpan DefaultLength = TimeSpan.FromHours(3);
    private static readonly TimeSpan DateOnlyLength = TimeSpan.FromHours(12);
    private static readonly TimeSpan LongestWindow = TimeSpan.FromHours(24);

    /// <summary>
    /// Plans don't store a country; weather providers are licensed per country. The plan's currency says it, else its time
    /// zone for the two markets. Null (no weather line) when neither does.
    /// </summary>
    public static string? CountryOf(string? currency, string timeZoneId) => currency?.ToUpperInvariant() switch
    {
        "USD" => "US",
        "INR" => "IN",
        _ => timeZoneId is "Asia/Kolkata" or "Asia/Calcutta" ? "IN"
            : timeZoneId.StartsWith("America/", StringComparison.Ordinal) && UsZones.Contains(timeZoneId) || timeZoneId == "Pacific/Honolulu" ? "US"
            : null,
    };

    private static readonly HashSet<string> UsZones = new(StringComparer.Ordinal)
    {
        "America/New_York", "America/Detroit", "America/Chicago", "America/Denver", "America/Boise", "America/Phoenix",
        "America/Los_Angeles", "America/Anchorage", "America/Juneau", "America/Indiana/Indianapolis", "America/Kentucky/Louisville",
    };

    /// <summary>The hours the plan covers: from its start to its last step's end (or two hours after its last start).</summary>
    public static (DateTimeOffset From, DateTimeOffset To) Window(PlanRecord plan, DateTimeOffset startUtc, bool hasTime)
    {
        if (!hasTime)
        {
            return (startUtc, startUtc + DateOnlyLength);
        }

        var ends = plan.Items.Select(i => i.EndsAtUtc ?? i.StartsAtUtc?.AddHours(2)).Where(t => t is not null).Select(t => t!.Value).ToList();
        var end = ends.Count > 0 && ends.Max() > startUtc ? ends.Max() : startUtc + DefaultLength;
        return (startUtc, end - startUtc > LongestWindow ? startUtc + LongestWindow : end);
    }

    /// <summary>The line for the email, or null when the forecast has no hours for the plan's time.</summary>
    public static PlanWeatherNote? Describe(WeatherForecast forecast, DateTimeOffset from, DateTimeOffset to, string country, string near)
    {
        // Forecast hours are on the hour: the hour the plan starts in counts.
        var hours = forecast.Hours.Where(h => h.TimeUtc > from.AddHours(-1) && h.TimeUtc <= to).OrderBy(h => h.TimeUtc).ToList();
        if (hours.Count == 0)
        {
            return null;
        }

        var rain = hours.Max(h => h.ChanceOfRain);
        var (low, high) = (hours.Min(h => h.TemperatureC), hours.Max(h => h.TemperatureC));
        var temperature = Degrees(low, country) == Degrees(high, country)
            ? $"{Degrees(high, country)}{Unit(country)}"
            : $"{Degrees(low, country)}–{Degrees(high, country)}{Unit(country)}";
        var alerts = forecast.Alerts
            .Where(a => (a.EffectiveUtc ?? DateTimeOffset.MinValue) <= to && (a.ExpiresUtc ?? DateTimeOffset.MaxValue) >= from)
            .Select(a => string.IsNullOrWhiteSpace(a.Event) ? a.Headline : a.Event!)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(2)
            .ToList();

        var parts = new List<string>();
        if (alerts.Count > 0)
        {
            parts.Add($"Official weather warning near {near} during your plan: {string.Join("; ", alerts)}.");
        }

        if (rain >= RainLikelyPercent)
        {
            parts.Add($"Rain is likely during your plan ({rain}% chance).");
        }

        var condition = hours[0].Condition.Trim();
        parts.Add($"Forecast near {near}: {(condition.Length > 0 ? condition.ToLowerInvariant() + ", " : "")}{temperature}" +
            $"{(rain < RainLikelyPercent ? $", {rain}% chance of rain" : "")} (from {forecast.ProviderName}; forecasts change).");
        return new PlanWeatherNote(string.Join(" ", parts), alerts.Count > 0 || rain >= RainLikelyPercent);
    }

    private static string Degrees(double celsius, string country) =>
        Math.Round(country == "US" ? celsius * 9 / 5 + 32 : celsius).ToString("0", CultureInfo.InvariantCulture);

    private static string Unit(string country) => country == "US" ? "°F" : "°C";
}
