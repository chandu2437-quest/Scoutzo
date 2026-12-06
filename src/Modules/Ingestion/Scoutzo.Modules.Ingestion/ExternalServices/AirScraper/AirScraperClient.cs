using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;

namespace Scoutzo.Modules.Ingestion.ExternalServices.AirScraper;

/// <summary><c>AirScraper:ApiKey</c> is the RapidAPI key (user-secrets, never in git).</summary>
internal sealed class AirScraperOptions
{
    public const string Section = "AirScraper";

    /// <summary>The API's RapidAPI address; its host name is also sent as the <c>x-rapidapi-host</c> header.</summary>
    [Required]
    public Uri BaseUrl { get; set; } = new("https://sky-scrapper.p.rapidapi.com/");

    [Secret]
    public string? ApiKey { get; set; }

    /// <summary>How long fares and hotel prices for the same search are reused. Prices move by the hour; requests are scarce.</summary>
    [Range(1, 48)]
    public int CacheHours { get; set; } = 6;

    /// <summary>How many times a flight search that came back empty and unfinished is asked again. Each one is a billed request.</summary>
    [Range(0, 3)]
    public int MaxPolls { get; set; } = 1;

    /// <summary>A real key: not empty and not the provisioning placeholder "not-configured".</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey.Trim() != "not-configured";
}

/// <summary>
/// Air Scraper on RapidAPI: flight fares and hotel prices as Skyscanner shows them. It is an unofficial reader of
/// Skyscanner's site, not a licence from Skyscanner, so it sits behind the flag <c>LiveData.airscraper</c> (off in
/// production) and every answer carries its source and the time it was fetched.
/// <para>
/// <b>Every request is billed against a small monthly allowance</b> (20 on the free plan): airports and places are looked
/// up once and kept 90 days, a search's answer <see cref="AirScraperOptions.CacheHours"/>, both in the durable cache so
/// they survive restarts; and once the allowance is used the adapter answers null without calling until it resets.
/// Nothing personal is sent: airport codes, a place name, dates and a party size.
/// </para>
/// </summary>
internal sealed class AirScraperClient(
    HttpClient http,
    IOptions<AirScraperOptions> options,
    IMemoryCache memory,
    IDurableCache durable,
    TimeProvider time,
    ILogger<AirScraperClient> logger) : ITravelPriceSource
{
    public const string ProviderId = "airscraper";
    private const string UsedUpKey = "airscraper:used-up";
    private const string Market = "en-US";
    private static readonly TimeSpan LookupsValidFor = TimeSpan.FromDays(90);

    public string Id => ProviderId;

    public string Name => "Skyscanner (via Air Scraper)";

    public string? Attribution => "Prices as found on Skyscanner; they change often and are not offers from Scoutzo";

    public IReadOnlySet<LiveDataCapability> Capabilities { get; } =
        new HashSet<LiveDataCapability> { LiveDataCapability.FlightFares, LiveDataCapability.HotelPrices };

    public bool IsConfiguredFor(string country) => options.Value.IsConfigured;

    public async Task<FlightFares?> FlightFaresAsync(FlightFareQuery query, CancellationToken cancellationToken)
    {
        var from = query.FromAirport.ToUpperInvariant();
        var to = query.ToAirport.ToUpperInvariant();
        var key = string.Create(CultureInfo.InvariantCulture,
            $"airscraper-fares|{from}|{to}|{query.Depart:yyyy-MM-dd}|{query.Return:yyyy-MM-dd}|{query.Currency}|{query.Country}");
        return await KeptAsync(key, TimeSpan.FromHours(options.Value.CacheHours), async ct =>
        {
            if (await AirportAsync(from, ct) is not { } origin || await AirportAsync(to, ct) is not { } destination)
            {
                return null;
            }

            var search = $"api/v2/flights/searchFlights?originSkyId={origin.SkyId}&destinationSkyId={destination.SkyId}"
                         + $"&originEntityId={origin.EntityId}&destinationEntityId={destination.EntityId}"
                         + string.Create(CultureInfo.InvariantCulture, $"&date={query.Depart:yyyy-MM-dd}")
                         + (query.Return is { } back ? string.Create(CultureInfo.InvariantCulture, $"&returnDate={back:yyyy-MM-dd}") : "")
                         + $"&cabinClass=economy&adults=1&sortBy=best&currency={query.Currency}&market={Market}&countryCode={query.Country}";
            using var first = await GetAsync(search, ct);
            if (first is null)
            {
                return null;
            }

            var found = AirScraperParser.Flights(first.RootElement);
            // The first answer is often "still collecting" with nothing in it; the session then has the fares.
            for (var poll = 0; poll < options.Value.MaxPolls && found is { Fares.Count: 0, Complete: false, SessionId: { } session }; poll++)
            {
                using var next = await GetAsync(
                    $"api/v2/flights/searchIncomplete?sessionId={Uri.EscapeDataString(session)}&currency={query.Currency}&market={Market}&countryCode={query.Country}", ct);
                if (next is null)
                {
                    break;
                }

                found = AirScraperParser.Flights(next.RootElement);
            }

            // Nothing found and not finished: say "can't answer" rather than keep "no flights" for hours.
            return found is { Fares.Count: 0, Complete: false }
                ? null
                : new FlightFares(found.Fares, query.Currency, found.Complete, Name, Attribution, time.GetUtcNow());
        }, cancellationToken);
    }

    public async Task<HotelPrices?> HotelPricesAsync(HotelPriceQuery query, CancellationToken cancellationToken)
    {
        var place = query.Place.Trim();
        var key = string.Create(CultureInfo.InvariantCulture,
            $"airscraper-hotels|{place.ToUpperInvariant()}|{query.CheckIn:yyyy-MM-dd}|{query.CheckOut:yyyy-MM-dd}|{query.Adults}|{query.Rooms}|{query.Currency}|{query.Country}");
        return await KeptAsync(key, TimeSpan.FromHours(options.Value.CacheHours), async ct =>
        {
            var entity = await KeptAsync($"airscraper-place|{query.Country}|{place.ToUpperInvariant()}", LookupsValidFor, async c =>
            {
                using var answer = await GetAsync($"api/v1/hotels/searchDestinationOrHotel?query={Uri.EscapeDataString(place)}", c);
                return answer is null ? null : AirScraperParser.HotelPlace(answer.RootElement, query.Latitude, query.Longitude);
            }, ct);
            if (entity is null)
            {
                return null;
            }

            var search = $"api/v1/hotels/searchHotels?entityId={entity.EntityId}"
                         + string.Create(CultureInfo.InvariantCulture, $"&checkin={query.CheckIn:yyyy-MM-dd}&checkout={query.CheckOut:yyyy-MM-dd}&adults={query.Adults}&rooms={query.Rooms}")
                         + $"&limit=30&sorting=-relevance&currency={query.Currency}&market={Market}&countryCode={query.Country}";
            using var answer = await GetAsync(search, ct);
            if (answer is null)
            {
                return null;
            }

            var found = AirScraperParser.Hotels(answer.RootElement);
            return found is { Hotels.Count: 0, Complete: false }
                ? null
                : new HotelPrices(found.Hotels, query.Currency, found.PriceNote, found.Complete, Name, Attribution, time.GetUtcNow());
        }, cancellationToken);
    }

    /// <summary>The provider's ids for an airport, from its IATA code. Kept 90 days: one request per airport, not per search.</summary>
    private Task<AirportRef?> AirportAsync(string code, CancellationToken cancellationToken) =>
        KeptAsync($"airscraper-airport|{code}", LookupsValidFor, async ct =>
        {
            using var answer = await GetAsync($"api/v1/flights/searchAirport?query={code}&locale={Market}", ct);
            return answer is null ? null : AirScraperParser.Airport(answer.RootElement, code);
        }, cancellationToken);

    /// <summary>Memory, then the durable cache, then the provider. A null (couldn't answer) is never kept.</summary>
    private async Task<T?> KeptAsync<T>(string key, TimeSpan validFor, Func<CancellationToken, Task<T?>> create, CancellationToken cancellationToken)
        where T : class
    {
        if (memory.TryGetValue(key, out T? held) && held is not null)
        {
            return held;
        }

        var value = await durable.GetOrCreateFoundAsync(key, validFor, create, cancellationToken);
        if (value is not null)
        {
            memory.Set(key, value, validFor);
        }

        return value;
    }

    /// <summary>One billed request. Null when the allowance is used up (and then no calls until it resets) or the API refused the search.</summary>
    private async Task<JsonDocument?> GetAsync(string path, CancellationToken cancellationToken)
    {
        if (memory.TryGetValue(UsedUpKey, out _))
        {
            return null;
        }

        using var response = await http.GetAsync(new Uri(options.Value.BaseUrl, path), HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var remaining = response.Headers.TryGetValues("x-ratelimit-requests-remaining", out var left)
                        && int.TryParse(left.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : (int?)null;
        if (response.StatusCode == HttpStatusCode.TooManyRequests || remaining <= 0)
        {
            var reset = response.Headers.TryGetValues("x-ratelimit-requests-reset", out var seconds)
                        && int.TryParse(seconds.FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ? s : 3600;
            // Checked again at least daily, in case the plan changed.
            memory.Set(UsedUpKey, true, TimeSpan.FromSeconds(Math.Clamp(reset, 60, 86_400)));
            Log.AllowanceUsedUp(logger);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                return null;
            }
        }

        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        var document = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        // Refusals come back as 200 with status false ("Invalid channel", a bad date): no answer, not an error to retry.
        if (document.RootElement.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.False)
        {
            Log.Refused(logger);
            document.Dispose();
            return null;
        }

        return document;
    }
}

/// <summary>The provider's two ids for an airport.</summary>
internal sealed record AirportRef(string SkyId, string EntityId);

/// <summary>The provider's id for the place hotels are searched in.</summary>
internal sealed record HotelPlaceRef(string EntityId);

internal static partial class Log
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Air Scraper's request allowance is used up; prices are off until it resets")]
    public static partial void AllowanceUsedUp(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Air Scraper refused a search")]
    public static partial void Refused(ILogger logger);
}
