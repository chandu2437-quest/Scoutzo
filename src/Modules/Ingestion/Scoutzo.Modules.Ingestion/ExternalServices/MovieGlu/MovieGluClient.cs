using Scoutzo.BuildingBlocks.Settings;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Ingestion.ExternalServices.MovieGlu;

/// <summary>
/// <c>MovieGlu</c> settings. Credentials are per territory (user-secrets / Key Vault, never in git):
/// <c>MovieGlu:Client</c>, <c>MovieGlu:Territories:{US|IN|XX}:ApiKey</c> and <c>:Authorization</c> ("Basic …").
/// With <see cref="Sandbox"/> on, every request uses the free sandbox (territory XX, placeholder cinemas around its fixed
/// test location), which keeps evaluation and paid quotas for real checks.
/// </summary>
internal sealed class MovieGluOptions
{
    public const string Section = "MovieGlu";
    public const string SandboxTerritory = "XX";

    [Required]
    public Uri BaseUrl { get; set; } = new("https://api-gate2.movieglu.com/");

    [Secret]
    public string? Client { get; set; }

    [Required]
    public string ApiVersion { get; set; } = "v201";

    public bool Sandbox { get; set; }

    /// <summary>The sandbox only has cinemas around this point ("lat;lng").</summary>
    public string SandboxGeolocation { get; set; } = "-22.0;14.0";

    public Dictionary<string, MovieGluTerritory> Territories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public MovieGluTerritory? CredentialsFor(string country) =>
        !MovieGluTerritory.IsSet(Client) ? null
        : Territories.TryGetValue(Sandbox ? SandboxTerritory : country, out var t) && t.IsComplete ? t
        : null;
}

internal sealed class MovieGluTerritory
{
    [Secret]
    public string? ApiKey { get; set; }

    [Secret]
    public string? Authorization { get; set; }

    public bool IsComplete => IsSet(ApiKey) && IsSet(Authorization);

    /// <summary>A real value: not empty and not the provisioning placeholder "not-configured".</summary>
    internal static bool IsSet(string? value) => !string.IsNullOrWhiteSpace(value) && value.Trim() != "not-configured";
}

/// <summary>
/// MovieGlu (developer.movieglu.com): cinemas showing a film near a point, its showtimes per format, and a purchase link per
/// screening. Every request counts against a quota (the US evaluation key allows 75), so answers are kept in memory briefly:
/// the films now showing for an hour, a title search for 6 hours, a film's showtimes for 30 minutes (spec v1.1 §7: showtimes 30–60 min), per ~10 km
/// area. Booking links are resolved per click and never cached. No ticket prices: MovieGlu's showtimes carry none.
/// </summary>
internal sealed class MovieGluClient(HttpClient http, IOptions<MovieGluOptions> options, IMemoryCache cache, TimeProvider time)
    : IShowtimeSource
{
    public const string ProviderId = "movieglu";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { NumberHandling = JsonNumberHandling.AllowReadingFromString };

    public string Id => ProviderId;

    public string Name => "MovieGlu";

    public string? Attribution => "Showtimes from MovieGlu";

    public IReadOnlySet<LiveDataCapability> Capabilities { get; } =
        new HashSet<LiveDataCapability> { LiveDataCapability.Showtimes, LiveDataCapability.BookingLinks };

    public bool IsConfiguredFor(string country) => options.Value.CredentialsFor(country) is not null;

    public async Task<ShowtimeResult> SearchAsync(ShowtimeQuery query, CancellationToken cancellationToken)
    {
        var o = options.Value;
        var geolocation = Geolocation(query.Latitude, query.Longitude);
        var films = await FilmsNowShowingAsync(query.Country, geolocation, cancellationToken);

        // "Now showing" is only the 25 most popular films nearby, so limited releases (e.g. a Telugu film in Dallas) need the
        // title search. Its answer is matched the same strict way (IMDb id first).
        var film = Match(films, query.ImdbId, query.Title)
            ?? Match(await cache.GetOrCreateAsync(Key("search", query.Country, geolocation, Normalize(query.Title)), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6);
                var found = await GetAsync<FilmsNowShowing>(
                    $"filmLiveSearch/?query={Uri.EscapeDataString(query.Title)}&n=10", query.Country, geolocation, cancellationToken);
                return found?.Films ?? [];
            }) ?? [], query.ImdbId, query.Title);
        if (film is null)
        {
            return new ShowtimeResult(Name, Attribution, o.Sandbox, null, [], time.GetUtcNow());
        }

        var date = query.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var limit = Math.Clamp(query.Limit, 1, 25);
        var showtimes = await cache.GetOrCreateAsync(Key("showtimes", query.Country, geolocation, film.FilmId, date, limit), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30);
            return await GetAsync<FilmShowTimes>(
                $"filmShowTimes/?film_id={film.FilmId}&date={date}&n={limit}", query.Country, geolocation, cancellationToken);
        });

        var cinemas = (showtimes?.Cinemas ?? [])
            .Select(c => new ProviderCinemaShowtimes(
                c.CinemaId.ToString(CultureInfo.InvariantCulture),
                c.CinemaName ?? "Cinema",
                Clean(c.Address),
                Clean(c.City),
                c.Lat,
                c.Lng,
                [.. (c.Showings ?? []).Select(s => new ProviderScreeningFormat(
                        s.Key,
                        [.. (s.Value.Times ?? [])
                            .Where(t => IsTime(t.StartTime))
                            .Select(t => new ProviderScreening(t.StartTime!, IsTime(t.EndTime) ? t.EndTime : null))]))
                    .Where(f => f.Screenings.Count > 0)]))
            .Where(c => c.Formats.Count > 0)
            .ToList();
        return new ShowtimeResult(Name, Attribution, o.Sandbox, film.FilmId.ToString(CultureInfo.InvariantCulture), cinemas, time.GetUtcNow());
    }

    public async Task<NowShowingResult> NowShowingAsync(string country, double latitude, double longitude, CancellationToken cancellationToken)
    {
        var films = await FilmsNowShowingAsync(country, Geolocation(latitude, longitude), cancellationToken);
        return new NowShowingResult(Name, Attribution, options.Value.Sandbox,
            [.. films.Where(f => !string.IsNullOrWhiteSpace(f.FilmName))
                .Select(f => new ProviderFilm(f.FilmId.ToString(CultureInfo.InvariantCulture), string.IsNullOrWhiteSpace(f.ImdbTitleId) ? null : f.ImdbTitleId, f.FilmName!))],
            time.GetUtcNow());
    }

    /// <summary>MovieGlu's 25 most popular films near the point; shared by the now-showing list and the showtimes search.</summary>
    private async Task<List<Film>> FilmsNowShowingAsync(string country, string geolocation, CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(Key("films", country, geolocation), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var page = await GetAsync<FilmsNowShowing>("filmsNowShowing/?n=25", country, geolocation, cancellationToken);
            return page?.Films ?? [];
        }) ?? [];

    public async Task<string?> GetBookingUrlAsync(BookingLinkQuery query, CancellationToken cancellationToken)
    {
        var date = query.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var confirmation = await GetAsync<PurchaseConfirmation>(
            $"purchaseConfirmation/?cinema_id={Uri.EscapeDataString(query.CinemaId)}&film_id={Uri.EscapeDataString(query.FilmId)}" +
            $"&date={date}&time={Uri.EscapeDataString(query.Start)}",
            query.Country, Geolocation(query.Latitude, query.Longitude), cancellationToken);
        return SafeLink(confirmation?.Url);
    }

    /// <summary>
    /// Only an absolute https link leaves the server (spec v1.1 §7). MovieGlu's US links are plain http on a relay that
    /// redirects itself to https (relay.mvtx.us), so http is upgraded to https on the same host and path; anything else
    /// (javascript:, relative, other schemes) is dropped.
    /// </summary>
    internal static string? SafeLink(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https") || string.IsNullOrEmpty(url.Host))
        {
            return null;
        }

        return new UriBuilder(url) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri.AbsoluteUri;
    }

    /// <summary>The film with the same IMDb id; otherwise the only film with exactly the same title (no guessing between two).</summary>
    internal static Film? Match(IReadOnlyList<Film> films, string? imdbId, string title)
    {
        if (!string.IsNullOrWhiteSpace(imdbId)
            && films.FirstOrDefault(f => string.Equals(f.ImdbTitleId, imdbId, StringComparison.OrdinalIgnoreCase)) is { } byId)
        {
            return byId;
        }

        var sameTitle = films.Where(f => Normalize(f.FilmName) == Normalize(title)).ToList();
        return sameTitle.Count == 1 && (string.IsNullOrWhiteSpace(imdbId) || string.IsNullOrWhiteSpace(sameTitle[0].ImdbTitleId))
            ? sameTitle[0]
            : null;
    }

    private string Geolocation(double latitude, double longitude) =>
        options.Value.Sandbox
            ? options.Value.SandboxGeolocation
            // ~10 km cells: plenty for "cinemas near you", and nearby viewers share cached answers.
            : string.Create(CultureInfo.InvariantCulture, $"{Math.Round(latitude, 1):0.0};{Math.Round(longitude, 1):0.0}");

    private async Task<T?> GetAsync<T>(string path, string country, string? geolocation, CancellationToken cancellationToken)
        where T : class
    {
        var o = options.Value;
        var credentials = o.CredentialsFor(country) ?? throw new InvalidOperationException($"MovieGlu has no credentials for {country}.");
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("client", o.Client);
        request.Headers.TryAddWithoutValidation("x-api-key", credentials.ApiKey);
        request.Headers.TryAddWithoutValidation("authorization", credentials.Authorization);
        request.Headers.TryAddWithoutValidation("territory", o.Sandbox ? MovieGluOptions.SandboxTerritory : country.ToUpperInvariant());
        request.Headers.TryAddWithoutValidation("api-version", o.ApiVersion);
        request.Headers.TryAddWithoutValidation(
            "device-datetime", time.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture));
        if (geolocation is not null)
        {
            request.Headers.TryAddWithoutValidation("geolocation", geolocation);
        }

        using var response = await http.SendAsync(request, cancellationToken);
        // 204: nothing matches (e.g. the film isn't showing nearby on that date).
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
    }

    private static string Key(params object[] parts) => "movieglu:" + string.Join('|', parts);

    private static bool IsTime(string? value) =>
        value is { Length: 5 } && TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>The sandbox fills unknown address parts with their field names ("address2", "city"); drop those.</summary>
    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) || value is "address" or "address2" or "city" or "State" or "Zip" or "county" ? null : value.Trim();

    private static string Normalize(string? value) =>
        new([.. (value ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    internal sealed record Film(
        [property: JsonPropertyName("film_id")] int FilmId,
        [property: JsonPropertyName("imdb_title_id")] string? ImdbTitleId,
        [property: JsonPropertyName("film_name")] string? FilmName);

    private sealed record FilmsNowShowing([property: JsonPropertyName("films")] List<Film>? Films);

    private sealed record FilmShowTimes([property: JsonPropertyName("cinemas")] List<Cinema>? Cinemas);

    private sealed record Cinema(
        [property: JsonPropertyName("cinema_id")] int CinemaId,
        [property: JsonPropertyName("cinema_name")] string? CinemaName,
        [property: JsonPropertyName("address")] string? Address,
        [property: JsonPropertyName("city")] string? City,
        [property: JsonPropertyName("lat")] double? Lat,
        [property: JsonPropertyName("lng")] double? Lng,
        [property: JsonPropertyName("showings")] Dictionary<string, Showing>? Showings);

    private sealed record Showing([property: JsonPropertyName("times")] List<ShowTime>? Times);

    private sealed record ShowTime(
        [property: JsonPropertyName("start_time")] string? StartTime,
        [property: JsonPropertyName("end_time")] string? EndTime);

    private sealed record PurchaseConfirmation([property: JsonPropertyName("url")] string? Url);
}
