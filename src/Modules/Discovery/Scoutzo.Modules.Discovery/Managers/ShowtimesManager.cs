using System.Globalization;
using System.Text.RegularExpressions;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// "Showtimes near you" on a movie's page (spec v1.1 §3 / §11): which cinemas show it on a date, grouped by format, from the
/// showtimes provider the registry allows for the country. Around the viewer's rounded position, or else their city (found
/// with one places search). Today's screenings that already started are left out. Nothing is invented: no provider means
/// Supported = false, a film the provider doesn't list means no cinemas, and prices are never shown (the feed has none).
/// </summary>
internal sealed partial class ShowtimesManager(
    IShowtimeProvider showtimes,
    ILiveDataCoverage coverage,
    ICatalogQueries catalog,
    CityPoints cityPoints,
    IMarkets markets,
    TimeProvider time,
    ILogger<ShowtimesManager> logger)
{
    public const int DaysAhead = 13;
    private const int CinemaLimit = 10;

    public Dictionary<string, string[]> Validate(ShowtimesRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.ItemId is null)
        {
            errors["itemId"] = ["itemId is required."];
        }

        ValidateCommon(errors, request.Country, request.Latitude, request.Longitude, request.TimeZone);
        if (request.City?.Length > 100)
        {
            errors["city"] = ["city can be at most 100 characters."];
        }

        if (request.Date is not null && ParseDate(request.Date) is null)
        {
            errors["date"] = ["date must be yyyy-MM-dd."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="Validate"/> returned no errors.</summary>
    public async Task<ShowtimesResponse> SearchAsync(ShowtimesRequest request, CancellationToken ct)
    {
        var market = markets.Find(request.Country!.Trim())!;
        var zone = LocalClock.Resolve(request.TimeZone, market.Country, out _);
        var now = TimeZoneInfo.ConvertTime(time.GetUtcNow(), zone);
        var today = DateOnly.FromDateTime(now.DateTime);
        var date = request.Date is null ? today : ParseDate(request.Date)!.Value;
        var dateText = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ShowtimesResponse Empty(string? note, bool supported = true, string? provider = null, string? near = null) =>
            new(supported, provider, null, false, dateText, near, null, [], note, null, null, null);

        var support = (await coverage.GetCoverageAsync(market.Country, ct)).Capabilities
            .First(c => c.Capability == LiveDataCapability.Showtimes);
        if (!support.Supported)
        {
            return Empty("Showtimes aren't available in this country yet.", supported: false);
        }

        if (date < today || date > today.AddDays(DaysAhead))
        {
            return Empty($"Showtimes are listed for today and the next {DaysAhead} days.", provider: support.ProviderName);
        }

        var summary = (await catalog.GetSummariesAsync([request.ItemId!.Value], ct)).FirstOrDefault();
        if (summary is null || summary.Kind != "movie")
        {
            return Empty("Showtimes are only for movies.", provider: support.ProviderName);
        }

        var (lat, lng, near) = await SearchPointAsync(request, market.Country, ct);
        if (lat is null || lng is null)
        {
            return Empty("Share your location or choose a city to see showtimes.", provider: support.ProviderName);
        }

        ShowtimeResult? found;
        try
        {
            var imdb = await catalog.GetExternalIdAsync(summary.Id, "imdb", ct);
            found = await showtimes.SearchAsync(
                new ShowtimeQuery(market.Country, imdb, summary.Title, date, lat.Value, lng.Value, CinemaLimit), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Showtimes provider {Provider} failed.", support.ProviderName);
            return Empty("Showtimes couldn't be loaded right now. Please try again shortly.", provider: support.ProviderName, near: near);
        }

        if (found is null)
        {
            return Empty("Showtimes aren't available in this country yet.", supported: false);
        }

        // Today: only screenings that haven't started (cinema-local times; the cinema is near the viewer, so their zone).
        var earliest = date == today ? TimeOnly.FromDateTime(now.DateTime) : TimeOnly.MinValue;
        var cinemas = found.Cinemas
            .Select(c => new ShowtimeCinema(
                c.CinemaId,
                c.Name,
                string.Join(", ", new[] { c.Address, c.City }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } a ? a : null,
                !found.IsTestData && c.Latitude is { } clat && c.Longitude is { } clng
                    ? (int)Math.Round(NearbyPlacesManager.DistanceMeters(lat.Value, lng.Value, clat, clng))
                    : null,
                [.. c.Formats
                    .Select(f => new ShowtimeFormat(f.Name, [.. f.Screenings
                        .Where(s => TimeOnly.ParseExact(s.Start, "HH:mm", CultureInfo.InvariantCulture) >= earliest)
                        .Select(s => new ShowtimeSlot(s.Start, s.End))]))
                    .Where(f => f.Times.Count > 0)]))
            .Where(c => c.Formats.Count > 0)
            .OrderBy(c => c.DistanceMeters ?? int.MaxValue)
            .ToList();

        var note = found.FilmId is null
            ? $"{found.ProviderName} doesn't list {summary.Title} at cinemas {near} on this date."
            : cinemas.Count == 0
                ? $"No more screenings of {summary.Title} {near} on this date."
                : null;
        return new ShowtimesResponse(true, found.ProviderName, found.Attribution, found.IsTestData, dateText, near, found.FilmId,
            cinemas, note, found.RetrievedAtUtc, lat, lng);
    }

    public Dictionary<string, string[]> Validate(BookingLinkRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        ValidateCommon(errors, request.Country, request.Latitude, request.Longitude, null);
        if (request.Latitude is null)
        {
            errors["latitude"] = ["latitude and longitude are required."];
        }

        if (request.FilmId is null || !ProviderId().IsMatch(request.FilmId) || request.CinemaId is null || !ProviderId().IsMatch(request.CinemaId))
        {
            errors["filmId"] = ["filmId and cinemaId must be provider ids from the showtimes search."];
        }

        if (request.Date is null || ParseDate(request.Date) is null)
        {
            errors["date"] = ["date must be yyyy-MM-dd."];
        }

        if (request.Start is null || !TimeOnly.TryParseExact(request.Start, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            errors["start"] = ["start must be HH:mm."];
        }

        return errors;
    }

    /// <summary>Call only after <see cref="Validate(BookingLinkRequest)"/> returned no errors.</summary>
    public async Task<BookingLinkResponse> BookingLinkAsync(BookingLinkRequest request, CancellationToken ct)
    {
        var country = markets.Find(request.Country!.Trim())!.Country;
        BookingLinkResult? link;
        try
        {
            link = await showtimes.GetBookingLinkAsync(
                new BookingLinkQuery(country, request.FilmId!, request.CinemaId!, ParseDate(request.Date!)!.Value, request.Start!,
                    Math.Round(request.Latitude!.Value, 3), Math.Round(request.Longitude!.Value, 3)), ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Booking link lookup failed.");
            return new BookingLinkResponse(null, null, time.GetUtcNow(), "The booking link couldn't be loaded right now. Please try again.");
        }

        return link switch
        {
            null => new BookingLinkResponse(null, null, time.GetUtcNow(), "Booking links aren't available in this country yet."),
            { Url: null } => new BookingLinkResponse(null, link.ProviderName, link.CheckedAtUtc, "This cinema has no online booking link. Contact the cinema directly."),
            _ => new BookingLinkResponse(link.Url, link.ProviderName, link.CheckedAtUtc, null),
        };
    }

    /// <summary>The viewer's rounded position, or a point in their city (cached a day).</summary>
    private async Task<(double? Lat, double? Lng, string Near)> SearchPointAsync(ShowtimesRequest request, string country, CancellationToken ct)
    {
        if (request.Latitude is { } la && request.Longitude is { } lo)
        {
            return (Math.Round(la, 3), Math.Round(lo, 3), "near you");
        }

        var city = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        var point = city is null ? null : await cityPoints.FindAsync(country, city, ct);
        return (point?.Latitude, point?.Longitude, city is null ? "near you" : $"in {city}");
    }

    private void ValidateCommon(Dictionary<string, string[]> errors, string? country, double? latitude, double? longitude, string? timeZone)
    {
        if (country is null || markets.Find(country.Trim()) is null)
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        if ((latitude is null) != (longitude is null))
        {
            errors["latitude"] = ["Send both latitude and longitude, or neither."];
        }
        else if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            errors["latitude"] = ["latitude/longitude are out of range."];
        }

        if (timeZone is not null && LocalClock.FindTimeZone(timeZone) is null)
        {
            errors["timeZone"] = ["timeZone must be an IANA time zone, e.g. Asia/Kolkata."];
        }
    }

    private static DateOnly? ParseDate(string value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    [GeneratedRegex("^[A-Za-z0-9_-]{1,40}$")]
    private static partial Regex ProviderId();
}
