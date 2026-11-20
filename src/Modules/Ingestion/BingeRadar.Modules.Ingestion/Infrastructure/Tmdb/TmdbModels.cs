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
    TmdbExternalIds? ExternalIds);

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
