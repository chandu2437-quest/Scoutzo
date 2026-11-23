using System.Globalization;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Resolves where and when an experience is planned (Dynamic Experience spec §9 "Context precedence"). Where: the viewer's
/// rounded position, else their city's centre and id (cached a day), else nothing (local results then ask for a city; a
/// precise location is never inferred). When: the browser's zone, else the zone at that point (routing provider), else the
/// state's main zone (US), else the country's.
/// Currency and distance unit come from the market (US: USD, miles; India: INR, km); currencies are never converted.
/// </summary>
internal sealed class ExperienceContextManager(CityPoints cities, IRoutingProvider routing, IMarkets markets, TimeProvider time, ILogger<ExperienceContextManager> logger)
{
    public Dictionary<string, string[]> Validate(ContextRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.Country is null || markets.Find(request.Country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if ((request.Latitude is null) != (request.Longitude is null) || request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
        {
            errors["latitude"] = ["Send both latitude and longitude (in range), or neither."];
        }

        if (request.City?.Length > 100 || request.Region is { Length: > 3 })
        {
            errors["city"] = ["city can be at most 100 characters and region a subdivision code such as TX."];
        }

        if (request.TimeZone is not null && LocalClock.FindTimeZone(request.TimeZone) is null)
        {
            errors["timeZone"] = ["timeZone must be an IANA time zone, e.g. America/Chicago."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="Validate"/> returned no errors.</summary>
    public async Task<ExperienceContext> ResolveAsync(ContextRequest request, CancellationToken ct)
    {
        var country = markets.Find(request.Country!.Trim())!.Country;
        var region = string.IsNullOrWhiteSpace(request.Region) ? null : request.Region.Trim().ToUpperInvariant();
        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();

        string? cityId = null;
        double? lat = null, lng = null;
        var source = LocationSource.None;
        if (request.Latitude is { } la && request.Longitude is { } lo)
        {
            (lat, lng, source) = (Math.Round(la, 3), Math.Round(lo, 3), LocationSource.Position);
        }

        if (city is not null && await cities.FindCityAsync(country, region, city, ct) is { } found)
        {
            cityId = found.ExternalId;
            if (source == LocationSource.None)
            {
                (lat, lng, source) = (found.Latitude, found.Longitude, LocationSource.City);
            }
        }

        var (zoneId, zoneSource) = ResolveZone(request.TimeZone, country, region);
        if (zoneSource != TimeZoneSource.Browser && lat is { } plat && lng is { } plng)
        {
            // Better than a state's main zone: the zone at the actual point (split states, travellers).
            try
            {
                if (await routing.TimeZoneAtAsync(country, plat, plng, ct) is { } atPoint && LocalClock.FindTimeZone(atPoint) is not null)
                {
                    (zoneId, zoneSource) = (atPoint, TimeZoneSource.Location);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Time zone lookup failed; using the {Source} zone.", zoneSource);
            }
        }

        var zone = LocalClock.FindTimeZone(zoneId)!;
        var now = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone);
        var (currency, unit) = MarketUnits(country);
        return new ExperienceContext(
            country,
            region,
            city,
            cityId,
            lat,
            lng,
            source,
            zoneId,
            zoneSource,
            now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            now.ToString("HH:mm", CultureInfo.InvariantCulture),
            (int)now.Offset.TotalMinutes,
            currency,
            unit,
            source switch
            {
                LocationSource.Position => "near you",
                LocationSource.City => $"in {city}",
                _ => null,
            });
    }

    /// <summary>The browser's zone wins; else the state's main zone; else the country's.</summary>
    internal static (string Zone, TimeZoneSource Source) ResolveZone(string? browserZone, string country, string? region)
    {
        if (browserZone is not null && LocalClock.FindTimeZone(browserZone) is not null)
        {
            return (browserZone, TimeZoneSource.Browser);
        }

        if (country == "US" && region is not null && UsStateZones.TryGetValue(region, out var stateZone))
        {
            return (stateZone, TimeZoneSource.Region);
        }

        return (country == "IN" ? "Asia/Kolkata" : "America/New_York", TimeZoneSource.Country);
    }

    internal static (string Currency, string DistanceUnit) MarketUnits(string country) => country switch
    {
        "IN" => ("INR", "km"),
        _ => ("USD", "miles"),
    };

    /// <summary>
    /// Each state's main zone. States split between zones use the zone most of their people live in (e.g. TX Central, TN
    /// Central, KY Eastern, FL Eastern); the browser's own zone overrides this whenever it is sent.
    /// </summary>
    private static readonly Dictionary<string, string> UsStateZones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CT"] = "America/New_York", ["DE"] = "America/New_York", ["DC"] = "America/New_York", ["FL"] = "America/New_York",
        ["GA"] = "America/New_York", ["KY"] = "America/New_York", ["ME"] = "America/New_York", ["MD"] = "America/New_York",
        ["MA"] = "America/New_York", ["NH"] = "America/New_York", ["NJ"] = "America/New_York", ["NY"] = "America/New_York",
        ["NC"] = "America/New_York", ["OH"] = "America/New_York", ["PA"] = "America/New_York", ["RI"] = "America/New_York",
        ["SC"] = "America/New_York", ["VT"] = "America/New_York", ["VA"] = "America/New_York", ["WV"] = "America/New_York",
        ["MI"] = "America/Detroit", ["IN"] = "America/Indiana/Indianapolis",
        ["AL"] = "America/Chicago", ["AR"] = "America/Chicago", ["IL"] = "America/Chicago", ["IA"] = "America/Chicago",
        ["KS"] = "America/Chicago", ["LA"] = "America/Chicago", ["MN"] = "America/Chicago", ["MS"] = "America/Chicago",
        ["MO"] = "America/Chicago", ["NE"] = "America/Chicago", ["ND"] = "America/Chicago", ["OK"] = "America/Chicago",
        ["SD"] = "America/Chicago", ["TN"] = "America/Chicago", ["TX"] = "America/Chicago", ["WI"] = "America/Chicago",
        ["CO"] = "America/Denver", ["MT"] = "America/Denver", ["NM"] = "America/Denver", ["UT"] = "America/Denver",
        ["WY"] = "America/Denver", ["ID"] = "America/Boise", ["AZ"] = "America/Phoenix",
        ["CA"] = "America/Los_Angeles", ["NV"] = "America/Los_Angeles", ["OR"] = "America/Los_Angeles", ["WA"] = "America/Los_Angeles",
        ["AK"] = "America/Anchorage", ["HI"] = "Pacific/Honolulu", ["PR"] = "America/Puerto_Rico",
    };
}
