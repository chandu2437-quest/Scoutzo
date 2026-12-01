using Scoutzo.BuildingBlocks.Settings;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Ingestion.ExternalServices.WeatherApi;

/// <summary><c>WeatherApi:ApiKey</c> (user-secrets / Key Vault, never in git).</summary>
internal sealed class WeatherApiOptions
{
    public const string Section = "WeatherApi";

    [Required]
    public Uri BaseUrl { get; set; } = new("https://api.weatherapi.com/v1/");

    [Secret]
    public string? ApiKey { get; set; }

    /// <summary>A real key: not empty and not the provisioning placeholder "not-configured".</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey.Trim() != "not-configured";
}

/// <summary>
/// WeatherAPI.com forecasts (hourly temperature, rain chance, wind, condition), sunrise/sunset, official alerts and air
/// quality, for the US and India. Kept in memory for an hour per ~10 km cell and horizon (Routing &amp; Weather spec §2:
/// 30–60 min), never in SQL, so a city costs about one call an hour however many plans are composed.
/// </summary>
internal sealed class WeatherApiClient(HttpClient http, IOptions<WeatherApiOptions> options, IMemoryCache cache, TimeProvider time) : IWeatherSource
{
    public const string ProviderId = "weatherapi";
    public const int MaxDays = 7;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.AllowReadingFromString };

    public string Id => ProviderId;

    public string Name => "WeatherAPI.com";

    public string? Attribution => "Weather from WeatherAPI.com";

    public IReadOnlySet<LiveDataCapability> Capabilities { get; } = new HashSet<LiveDataCapability> { LiveDataCapability.Weather };

    public bool IsConfiguredFor(string country) => options.Value.IsConfigured;

    public async Task<WeatherForecast> ForecastAsync(double latitude, double longitude, int days, CancellationToken cancellationToken)
    {
        var at = string.Create(CultureInfo.InvariantCulture, $"{Math.Round(latitude, 1)},{Math.Round(longitude, 1)}");
        var n = Math.Clamp(days, 1, MaxDays);
        return (await cache.GetOrCreateAsync($"weatherapi:{at}:{n}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var url = new Uri(options.Value.BaseUrl,
                $"forecast.json?key={Uri.EscapeDataString(options.Value.ApiKey ?? "")}&q={at}&days={n}&aqi=yes&alerts=yes");
            using var response = await http.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<WaForecast>(Json, cancellationToken)
                ?? throw new InvalidOperationException("WeatherAPI returned an empty forecast.");
            return Map(body, Name, Attribution, time.GetUtcNow());
        }))!;
    }

    internal static WeatherForecast Map(WaForecast body, string provider, string? attribution, DateTimeOffset now)
    {
        var days = body.Forecast?.Forecastday ?? [];
        return new WeatherForecast(
            provider,
            attribution,
            body.Location?.TzId,
            [.. days.Where(d => d.Date is { Length: 10 }).Select(d => new WeatherDay(
                d.Date!,
                Clock(d.Astro?.Sunrise),
                Clock(d.Astro?.Sunset),
                d.Day?.MaxtempC ?? 0,
                d.Day?.MintempC ?? 0,
                d.Day?.DailyChanceOfRain ?? 0,
                d.Day?.Condition?.Text?.Trim() ?? ""))],
            [.. days.SelectMany(d => d.Hour ?? []).Where(h => h.Time is { Length: 16 }).Select(h => new WeatherHour(
                DateTimeOffset.FromUnixTimeSeconds(h.TimeEpoch),
                h.Time!.Replace(' ', 'T'),
                h.TempC,
                h.ChanceOfRain,
                h.WindKph,
                h.Condition?.Text?.Trim() ?? "",
                h.IsDay == 1))],
            // Alerts are relayed as issued; the same warning can arrive once per affected zone, so duplicates are merged.
            [.. (body.Alerts?.Alert ?? [])
                .Where(a => !string.IsNullOrWhiteSpace(a.Headline) && (a.Expires is null || a.Expires > now))
                .GroupBy(a => (a.Event?.Trim(), a.Headline!.Trim()))
                .Select(g => g.First())
                .Select(a => new WeatherAlert(Clean(a.Event), a.Headline!.Trim(), Clean(a.Severity), Clean(a.Urgency), a.Effective, a.Expires,
                    Trim(a.Instruction, 600), Trim(a.Desc, 1200)))],
            body.Current?.AirQuality?.UsEpaIndex,
            now);
    }

    /// <summary>"05:39 PM" → "17:39"; null for "No sunset" and the like.</summary>
    internal static string? Clock(string? value) =>
        DateTime.TryParseExact(value?.Trim(), "hh:mm tt", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToString("HH:mm", CultureInfo.InvariantCulture) : null;

    internal sealed record WaForecast(WaLocation? Location, WaCurrent? Current, WaForecastBlock? Forecast, WaAlerts? Alerts);

    internal sealed record WaLocation([property: JsonPropertyName("tz_id")] string? TzId);

    internal sealed record WaCurrent([property: JsonPropertyName("air_quality")] WaAirQuality? AirQuality);

    internal sealed record WaAirQuality([property: JsonPropertyName("us-epa-index")] int? UsEpaIndex);

    internal sealed record WaForecastBlock([property: JsonPropertyName("forecastday")] List<WaDay>? Forecastday);

    internal sealed record WaDay(string? Date, WaDaySummary? Day, WaAstro? Astro, List<WaHour>? Hour);

    internal sealed record WaDaySummary(
        [property: JsonPropertyName("maxtemp_c")] double MaxtempC,
        [property: JsonPropertyName("mintemp_c")] double MintempC,
        [property: JsonPropertyName("daily_chance_of_rain")] int DailyChanceOfRain,
        WaCondition? Condition);

    internal sealed record WaAstro(string? Sunrise, string? Sunset);

    internal sealed record WaHour(
        [property: JsonPropertyName("time_epoch")] long TimeEpoch,
        string? Time,
        [property: JsonPropertyName("temp_c")] double TempC,
        [property: JsonPropertyName("chance_of_rain")] int ChanceOfRain,
        [property: JsonPropertyName("wind_kph")] double WindKph,
        WaCondition? Condition,
        [property: JsonPropertyName("is_day")] int IsDay);

    internal sealed record WaCondition(string? Text);

    internal sealed record WaAlerts(List<WaAlert>? Alert);

    internal sealed record WaAlert(
        string? Headline,
        string? Event,
        string? Severity,
        string? Urgency,
        DateTimeOffset? Effective,
        DateTimeOffset? Expires,
        string? Instruction,
        string? Desc);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Long official texts are cut at a sentence or word near <paramref name="max"/> characters.</summary>
    private static string? Trim(string? value, int max)
    {
        var text = Clean(value)?.Replace("\r\n", " ").Replace('\n', ' ');
        if (text is null || text.Length <= max)
        {
            return text;
        }

        var cut = text.LastIndexOfAny(['.', ' '], max);
        return text[..(cut > max / 2 ? cut : max)].TrimEnd() + "…";
    }
}
