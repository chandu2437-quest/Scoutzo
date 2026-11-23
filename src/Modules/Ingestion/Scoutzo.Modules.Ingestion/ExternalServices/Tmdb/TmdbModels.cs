using System.Text.Json.Serialization;

namespace Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;

// Only the TMDB fields Scoutzo uses. Names map from snake_case (see TmdbClient.Json).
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
    TmdbReleaseDates? ReleaseDates = null,
    TmdbCredits? Credits = null,
    long? Budget = null,
    long? Revenue = null);

/// <summary><c>append_to_response=credits</c>: cast in billing order and the crew.</summary>
internal sealed record TmdbCredits(IReadOnlyList<TmdbCastMember>? Cast, IReadOnlyList<TmdbCrewMember>? Crew);

internal sealed record TmdbCastMember(int Id, string? Name, string? Character, string? ProfilePath, int Order);

internal sealed record TmdbCrewMember(int Id, string? Name, string? Job, string? Department);

/// <summary><c>append_to_response=content_ratings</c> (TV): the age rating per country.</summary>
internal sealed record TmdbContentRatings(IReadOnlyList<TmdbContentRating>? Results);

internal sealed record TmdbContentRating([property: JsonPropertyName("iso_3166_1")] string Country, string? Rating);

internal sealed record TmdbCreator(int Id, string? Name);

/// <summary><c>append_to_response=release_dates</c>: per-country release events.</summary>
internal sealed record TmdbReleaseDates(IReadOnlyList<TmdbCountryReleases> Results);

internal sealed record TmdbCountryReleases(
    [property: JsonPropertyName("iso_3166_1")] string Country,
    IReadOnlyList<TmdbReleaseDate> ReleaseDates);

/// <param name="Type">1 premiere, 2 theatrical (limited), 3 theatrical, 4 digital, 5 physical, 6 TV.</param>
/// <param name="ReleaseDate">ISO date-time, e.g. 2022-03-25T00:00:00.000Z.</param>
internal sealed record TmdbReleaseDate(int Type, string? ReleaseDate, string? Note, string? Certification = null);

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
    TmdbExternalIds? ExternalIds,
    TmdbCredits? Credits = null,
    TmdbContentRatings? ContentRatings = null,
    IReadOnlyList<TmdbCreator>? CreatedBy = null);

internal sealed record TmdbDiscoverItem(int Id);

/// <summary><c>find/{external_id}?external_source=imdb_id</c>: TMDB ids for an IMDb id.</summary>
internal sealed record TmdbFindResult(IReadOnlyList<TmdbDiscoverItem>? MovieResults);

internal sealed record TmdbDiscoverPage(int Page, IReadOnlyList<TmdbDiscoverItem> Results, int TotalPages, int TotalResults);

/// <summary><c>movie/{id}/watch/providers</c> and <c>tv/{id}/watch/providers</c>: per-country lists (powered by JustWatch).</summary>
internal sealed record TmdbWatchProviders(Dictionary<string, TmdbCountryProviders>? Results);

internal sealed record TmdbCountryProviders(
    string? Link,
    List<TmdbWatchProvider>? Flatrate,
    List<TmdbWatchProvider>? Free,
    List<TmdbWatchProvider>? Ads,
    List<TmdbWatchProvider>? Rent,
    List<TmdbWatchProvider>? Buy);

internal sealed record TmdbWatchProvider(int ProviderId, string? ProviderName, string? LogoPath, int DisplayPriority);
