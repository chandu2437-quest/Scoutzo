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

namespace Scoutzo.Modules.Ingestion.ExternalServices.Here;

/// <summary><c>Here:ApiKey</c> (user-secrets / Key Vault, never in git).</summary>
internal sealed class HereOptions
{
    public const string Section = "Here";

    [Required]
    public Uri RouterUrl { get; set; } = new("https://router.hereapi.com/v8/");

    [Required]
    public Uri ReverseGeocodeUrl { get; set; } = new("https://revgeocode.search.hereapi.com/v1/");

    [Secret]
    public string? ApiKey { get; set; }

    /// <summary>A real key: not empty and not the provisioning placeholder "not-configured".</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey.Trim() != "not-configured";
}

/// <summary>
/// HERE Routing v8 (road distance and duration for car, pedestrian or scooter, traffic-aware for the departure time) and
/// reverse geocoding for a point's time zone. Answers are kept in memory only (routes 30 minutes per ~100 m and 15-minute
/// departure bucket; time zones a week per ~10 km), never in SQL. A failed or missing route is reported as such; callers
/// label their own estimate, never pass it off as a route.
/// </summary>
internal sealed class HereClient(HttpClient http, IOptions<HereOptions> options, IMemoryCache cache, TimeProvider time) : IRouteSource
{
    public const string ProviderId = "here";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Id => ProviderId;

    public string Name => "HERE";

    public string? Attribution => "Travel times from HERE";

    public IReadOnlySet<LiveDataCapability> Capabilities { get; } = new HashSet<LiveDataCapability> { LiveDataCapability.Routes };

    public bool IsConfiguredFor(string country) => options.Value.IsConfigured;

    public async Task<RouteEstimate?> RouteAsync(RouteQuery query, CancellationToken cancellationToken)
    {
        var mode = query.Mode switch
        {
            TravelMode.Walk => "pedestrian",
            TravelMode.Scooter => "scooter",
            _ => "car",
        };
        var from = Point(query.FromLatitude, query.FromLongitude, 3);
        var to = Point(query.ToLatitude, query.ToLongitude, 3);
        // 15-minute departure buckets: traffic barely changes within one, and nearby requests share answers.
        var bucket = DateTimeOffset.FromUnixTimeSeconds(query.DepartureUtc.ToUnixTimeSeconds() / 900 * 900);
        var departure = bucket < time.GetUtcNow() ? time.GetUtcNow() : bucket;
        var key = $"here:route:{mode}:{from}:{to}:{bucket.ToUnixTimeSeconds()}";
        return await cache.GetOrCreateAsync(key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
            var url = new Uri(options.Value.RouterUrl,
                $"routes?transportMode={mode}&origin={from}&destination={to}&return=summary,typicalDuration" +
                $"&departureTime={Uri.EscapeDataString(departure.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))}" +
                $"&apikey={Uri.EscapeDataString(options.Value.ApiKey ?? "")}");
            using var response = await http.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<HereRoutes>(Json, cancellationToken);
            var sections = body?.Routes?.FirstOrDefault()?.Sections;
            if (sections is not { Count: > 0 } || sections.Any(s => s.Summary is null))
            {
                return null; // no route (e.g. across water): the caller says so
            }

            var typical = sections.All(s => s.Summary!.TypicalDuration is not null) ? sections.Sum(s => s.Summary!.TypicalDuration!.Value) : (int?)null;
            return new RouteEstimate(sections.Sum(s => s.Summary!.Length), sections.Sum(s => s.Summary!.Duration), typical,
                query.Mode != TravelMode.Walk, Name, time.GetUtcNow());
        });
    }

    public async Task<string?> TimeZoneAtAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var at = Point(latitude, longitude, 1);
        return await cache.GetOrCreateAsync($"here:tz:{at}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(7);
            var url = new Uri(options.Value.ReverseGeocodeUrl, $"revgeocode?at={at}&show=tz&apiKey={Uri.EscapeDataString(options.Value.ApiKey ?? "")}");
            using var response = await http.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<HereGeocode>(Json, cancellationToken);
            return body?.Items?.FirstOrDefault()?.TimeZone?.Name;
        });
    }

    private static string Point(double latitude, double longitude, int digits) =>
        string.Create(CultureInfo.InvariantCulture, $"{Math.Round(latitude, digits)},{Math.Round(longitude, digits)}");

    internal sealed record HereRoutes([property: JsonPropertyName("routes")] List<HereRoute>? Routes);

    internal sealed record HereRoute([property: JsonPropertyName("sections")] List<HereSection>? Sections);

    internal sealed record HereSection([property: JsonPropertyName("summary")] HereSummary? Summary);

    internal sealed record HereSummary(
        [property: JsonPropertyName("length")] int Length,
        [property: JsonPropertyName("duration")] int Duration,
        [property: JsonPropertyName("typicalDuration")] int? TypicalDuration);

    internal sealed record HereGeocode([property: JsonPropertyName("items")] List<HereItem>? Items);

    internal sealed record HereItem([property: JsonPropertyName("timeZone")] HereTimeZone? TimeZone);

    internal sealed record HereTimeZone([property: JsonPropertyName("name")] string? Name);
}
