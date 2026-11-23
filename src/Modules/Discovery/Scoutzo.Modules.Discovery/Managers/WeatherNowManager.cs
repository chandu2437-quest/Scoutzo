using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Home's weather line and official warnings (Routing &amp; Weather spec §4 weather card). The forecast is the weather
/// provider's (cached an hour per area); suggestions come from fixed thresholds (spec "Weather suitability rules"), and
/// warnings are shown as issued (e.g. "Flood Watch").
/// </summary>
internal sealed class WeatherNowManager(
    ExperienceContextManager contexts,
    IWeatherProvider weather,
    TimeProvider time,
    ILogger<WeatherNowManager> logger)
{
    public const int RainLikelyPercent = 50;
    public const int RainAdvicePercent = 60;
    public const double HotC = 37;
    public const double WindyKph = 40;
    public const int PoorAirIndex = 4;

    public Dictionary<string, string[]> Validate(ContextRequest request) => contexts.Validate(request);

    /// <summary>Call only after <see cref="Validate"/> returned no errors.</summary>
    public async Task<WeatherNow> GetAsync(ContextRequest request, CancellationToken ct)
    {
        var context = await contexts.ResolveAsync(request, ct);
        WeatherNow Empty(string note, bool supported = true) =>
            new(supported, null, null, context.Near, null, null, null, null, null, null, null, null, null, [], null, null, note);
        if (context.Latitude is not { } lat || context.Longitude is not { } lng)
        {
            return Empty("Choose a city to see its weather.");
        }

        WeatherForecast? forecast;
        try
        {
            forecast = await weather.ForecastAsync(context.Country, lat, lng, 2, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Weather provider failed.");
            return Empty("The weather couldn't be loaded right now.");
        }

        if (forecast is null)
        {
            return Empty("Weather isn't available here yet.", supported: false);
        }

        var zone = LocalClock.FindTimeZone(forecast.TimeZone ?? context.TimeZone) ?? LocalClock.FindTimeZone(context.TimeZone)!;
        var now = time.GetUtcNow();
        var hours = forecast.Hours.Where(h => h.TimeUtc > now.AddHours(-1)).OrderBy(h => h.TimeUtc).ToList();
        var current = hours.FirstOrDefault();
        var next6 = hours.Where(h => h.TimeUtc <= now.AddHours(6)).ToList();
        var rainFrom = next6.FirstOrDefault(h => h.ChanceOfRain >= RainLikelyPercent);
        var today = forecast.Days.FirstOrDefault(d => d.Date == TimeZoneInfo.ConvertTime(now, zone).ToString("yyyy-MM-dd"))
            ?? forecast.Days.FirstOrDefault();
        var warnings = forecast.Alerts
            .Where(a => a.ExpiresUtc is null || a.ExpiresUtc > now)
            .Select(a => new WeatherWarning(a.Event, a.Headline, a.Severity, a.Urgency,
                a.ExpiresUtc is { } ends ? PlanClock.Local(TimeZoneInfo.ConvertTime(ends, zone).DateTime) : null, a.Instruction, a.Description))
            .ToList();
        var maxRain = next6.Count == 0 ? (int?)null : next6.Max(h => h.ChanceOfRain);
        return new WeatherNow(
            true,
            forecast.ProviderName,
            forecast.Attribution,
            context.Near,
            current?.TemperatureC,
            current?.Condition,
            current?.IsDay,
            maxRain,
            rainFrom?.LocalTime[11..],
            today?.MaxTemperatureC,
            today?.MinTemperatureC,
            today?.Sunset,
            forecast.AirQualityIndex,
            warnings,
            Advice(warnings, maxRain, rainFrom?.LocalTime[11..], next6, forecast.AirQualityIndex),
            forecast.RetrievedAtUtc,
            null);
    }

    /// <summary>The single most important suggestion, from fixed thresholds; null when the weather is unremarkable.</summary>
    internal static string? Advice(IReadOnlyList<WeatherWarning> warnings, int? maxRain, string? rainFrom, IReadOnlyList<WeatherHour> next6, int? airQuality)
    {
        if (warnings.Count > 0)
        {
            return "Official weather warning in effect: check it before heading out.";
        }

        if (maxRain >= RainAdvicePercent)
        {
            return rainFrom is null ? "Rain likely: indoor ideas first." : $"Rain likely from {Clock(rainFrom)}: indoor ideas first.";
        }

        if (next6.Any(h => h.TemperatureC >= HotC))
        {
            return "Very hot: indoor or evening plans are best.";
        }

        if (next6.Any(h => h.WindKph >= WindyKph))
        {
            return "Windy: skip exposed outdoor plans.";
        }

        return airQuality >= PoorAirIndex ? "Poor air quality: indoor plans are better." : null;
    }

    /// <summary>"18:00" → "6 PM", "18:30" → "6:30 PM".</summary>
    private static string Clock(string hhmm)
    {
        var h = int.Parse(hhmm[..2], System.Globalization.CultureInfo.InvariantCulture);
        var m = hhmm[3..5];
        return $"{(h % 12 == 0 ? 12 : h % 12)}{(m == "00" ? "" : ":" + m)} {(h < 12 ? "AM" : "PM")}";
    }
}
