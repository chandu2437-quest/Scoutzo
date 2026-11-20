using System.Text.Json.Serialization;

namespace BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;

// Only the TMDB fields BingeRadar uses. Names map from snake_case (see TmdbClient.Json).
// Dates are strings because TMDB sends "" for unknown dates.

internal sealed record TmdbGenre(int Id, string Name);

internal sealed record TmdbExternalIds(string? ImdbId);

internal sealed record TmdbMovie(
    int Id,
    string Title,
    string? OriginalTitle,
    string? OriginalLanguage,
    string? Overview,
    string? ReleaseDate,
    int? Runtime,
    string? PosterPath,
    string? BackdropPath,
    double VoteAverage,
    int VoteCount,
    double Popularity,
    string? Status,
    string? Tagline,
    IReadOnlyList<TmdbGenre>? Genres,
    TmdbExternalIds? ExternalIds,
    TmdbReleaseDates? ReleaseDates = null);

/// <summary><c>append_to_response=release_dates</c>: per-country release events.</summary>
internal sealed record TmdbReleaseDates(IReadOnlyList<TmdbCountryReleases> Results);

internal sealed record TmdbCountryReleases(
    [property: JsonPropertyName("iso_3166_1")] string Country,
    IReadOnlyList<TmdbReleaseDate> ReleaseDates);

/// <param name="Type">1 premiere, 2 theatrical (limited), 3 theatrical, 4 digital, 5 physical, 6 TV.</param>
/// <param name="ReleaseDate">ISO date-time, e.g. 2022-03-25T00:00:00.000Z.</param>
internal sealed record TmdbReleaseDate(int Type, string? ReleaseDate, string? Note);

internal sealed record TmdbTv(
    int Id,
    string Name,
    string? OriginalName,
    string? OriginalLanguage,
    string? Overview,
    string? FirstAirDate,
    IReadOnlyList<int>? EpisodeRunTime,
    int? NumberOfSeasons,
    int? NumberOfEpisodes,
    string? PosterPath,
    string? BackdropPath,
    double VoteAverage,
    int VoteCount,
    double Popularity,
    string? Status,
    string? Tagline,
    IReadOnlyList<TmdbGenre>? Genres,
    TmdbExternalIds? ExternalIds);

internal sealed record TmdbDiscoverItem(int Id);

internal sealed record TmdbDiscoverPage(int Page, IReadOnlyList<TmdbDiscoverItem> Results, int TotalPages, int TotalResults);
