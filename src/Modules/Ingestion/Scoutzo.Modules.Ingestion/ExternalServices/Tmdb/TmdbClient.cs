using Scoutzo.BuildingBlocks.Settings;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;

/// <summary>Configuration section <c>Tmdb</c>. The token is a secret: set it with user-secrets, never in appsettings.</summary>
internal sealed class TmdbOptions
{
    public const string Section = "Tmdb";

    /// <summary>TMDB "API Read Access Token" (v4 bearer token, preferred). A 32-character v3 "API Key" here also works.</summary>
    [Secret]
    public string? ReadAccessToken { get; set; }

    /// <summary>TMDB v3 "API Key", sent as the <c>api_key</c> query parameter. Used only when no read token is set.</summary>
    [Secret]
    public string? ApiKey { get; set; }

    [Required]
    public Uri BaseUrl { get; set; } = new("https://api.themoviedb.org/3/");

    /// <summary>TMDB language for titles and overviews. Original titles always come back as well.</summary>
    [Required, RegularExpression("^[a-z]{2}-[A-Z]{2}$")]
    public string Language { get; set; } = "en-US";

    public bool IsConfigured => BearerToken is not null || V3ApiKey is not null;

    /// <summary>The v4 token to send as <c>Authorization: Bearer</c>, if one is configured.</summary>
    public string? BearerToken => IsV3Key(ReadAccessToken) || string.IsNullOrWhiteSpace(ReadAccessToken) ? null : ReadAccessToken.Trim();

    /// <summary>The v3 key to send as <c>api_key</c>, when no v4 token is configured.</summary>
    public string? V3ApiKey =>
        BearerToken is not null ? null
        : IsV3Key(ReadAccessToken) ? ReadAccessToken!.Trim()
        : string.IsNullOrWhiteSpace(ApiKey) ? null : ApiKey.Trim();

    private static bool IsV3Key(string? value) =>
        value?.Trim() is { Length: 32 } v && v.All(char.IsAsciiHexDigit);
}

/// <summary>Typed HTTP client for the TMDB v3 API (authenticated with the v4 read token). Resilience is added at registration.</summary>
internal sealed class TmdbClient(HttpClient http, IOptions<TmdbOptions> options)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    private string Language => options.Value.Language;

    /// <returns>The movie, or null when TMDB has no movie with that id.</returns>
    public Task<TmdbMovie?> GetMovieAsync(int id, CancellationToken cancellationToken) =>
        GetOrNullAsync<TmdbMovie>($"movie/{id}?append_to_response=external_ids,release_dates,credits&language={Language}", cancellationToken);

    /// <returns>TMDB movie ids for an IMDb id ("tt…"); empty when TMDB doesn't know it.</returns>
    public async Task<IReadOnlyList<int>> FindMovieByImdbAsync(string imdbId, CancellationToken cancellationToken) =>
        [.. ((await GetOrNullAsync<TmdbFindResult>($"find/{Uri.EscapeDataString(imdbId)}?external_source=imdb_id", cancellationToken))
            ?.MovieResults ?? []).Select(r => r.Id)];

    /// <returns>The series, or null when TMDB has no TV show with that id.</returns>
    public Task<TmdbTv?> GetTvAsync(int id, CancellationToken cancellationToken) =>
        GetOrNullAsync<TmdbTv>($"tv/{id}?append_to_response=external_ids,credits,content_ratings&language={Language}", cancellationToken);

    /// <returns>Where the title streams, per country (TMDB, powered by JustWatch), or null when TMDB doesn't know it.</returns>
    public Task<TmdbWatchProviders?> GetWatchProvidersAsync(bool tv, int id, CancellationToken cancellationToken) =>
        GetOrNullAsync<TmdbWatchProviders>($"{(tv ? "tv" : "movie")}/{id}/watch/providers", cancellationToken);

    public bool IsConfigured => options.Value.IsConfigured;

    /// <summary>One page of <c>discover/movie</c> or <c>discover/tv</c>, most popular first.</summary>
    public async Task<TmdbDiscoverPage> DiscoverAsync(
        bool tv, string? originalLanguage, DateOnly? from, DateOnly? to, int page, CancellationToken cancellationToken)
    {
        var dateField = tv ? "first_air_date" : "primary_release_date";
        var query = new List<string>
        {
            "include_adult=false",
            "sort_by=popularity.desc",
            $"language={Language}",
            $"page={page.ToString(CultureInfo.InvariantCulture)}",
        };
        if (!string.IsNullOrWhiteSpace(originalLanguage))
        {
            query.Add($"with_original_language={Uri.EscapeDataString(originalLanguage)}");
        }

        if (from is { } f)
        {
            query.Add($"{dateField}.gte={f:yyyy-MM-dd}");
        }

        if (to is { } t)
        {
            query.Add($"{dateField}.lte={t:yyyy-MM-dd}");
        }

        var path = $"discover/{(tv ? "tv" : "movie")}?{string.Join('&', query)}";
        return await GetOrNullAsync<TmdbDiscoverPage>(path, cancellationToken)
               ?? new TmdbDiscoverPage(page, [], 0, 0);
    }

    /// <summary>One page of a per-country movie list: <c>now_playing</c> (in cinemas) or <c>upcoming</c>.</summary>
    public async Task<TmdbDiscoverPage> GetMovieListAsync(TmdbMovieList list, string region, int page, CancellationToken cancellationToken)
    {
        var name = list == TmdbMovieList.NowPlaying ? "now_playing" : "upcoming";
        var path = $"movie/{name}?region={Uri.EscapeDataString(region)}&language={Language}&page={page.ToString(CultureInfo.InvariantCulture)}";
        return await GetOrNullAsync<TmdbDiscoverPage>(path, cancellationToken) ?? new TmdbDiscoverPage(page, [], 0, 0);
    }

    /// <summary>
    /// One page of the movies with a digital (streaming) release in a country between two dates, most popular first.
    /// TMDB's release type 4 is "Digital"; the dates are the ones TMDB's editors recorded for that country.
    /// </summary>
    public async Task<TmdbDiscoverPage> GetDigitalReleasesAsync(string region, DateOnly from, DateOnly to, int page, CancellationToken cancellationToken)
    {
        var path = $"discover/movie?include_adult=false&sort_by=popularity.desc&language={Language}"
                   + $"&region={Uri.EscapeDataString(region)}&with_release_type=4"
                   + $"&release_date.gte={from:yyyy-MM-dd}&release_date.lte={to:yyyy-MM-dd}"
                   + $"&page={page.ToString(CultureInfo.InvariantCulture)}";
        return await GetOrNullAsync<TmdbDiscoverPage>(path, cancellationToken) ?? new TmdbDiscoverPage(page, [], 0, 0);
    }

    private async Task<T?> GetOrNullAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        // v3 keys travel in the query string. HttpClient logging redacts query strings, so the key is not logged.
        if (options.Value.V3ApiKey is { } apiKey)
        {
            path += $"{(path.Contains('?') ? '&' : '?')}api_key={Uri.EscapeDataString(apiKey)}";
        }

        using var response = await http.GetAsync(path, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
    }
}

internal enum TmdbMovieList
{
    NowPlaying,
    Upcoming,
}
