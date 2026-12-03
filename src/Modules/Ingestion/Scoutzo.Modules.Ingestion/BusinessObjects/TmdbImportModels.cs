namespace Scoutzo.Modules.Ingestion.BusinessObjects;

public enum TmdbMediaType
{
    Movie,
    Tv,
}

public enum TmdbImportStatus
{
    Created,
    Updated,
    Unchanged,
    NotFound,
    Failed,
}

/// <param name="CatalogItemId">The catalog id, when the title was imported (or already present and unchanged).</param>
public sealed record TmdbImportResult(int TmdbId, TmdbMediaType MediaType, Guid? CatalogItemId, TmdbImportStatus Status);

/// <param name="MediaType">Required: <c>movie</c> or <c>tv</c>.</param>
/// <param name="OriginalLanguage">ISO 639-1, e.g. <c>te</c>.</param>
/// <param name="ReleasedFrom">Inclusive. Movies: primary release date; series: first air date.</param>
/// <param name="Pages">TMDB result pages to import (20 titles each), 1..20.</param>
public sealed record TmdbDiscoverRequest(
    TmdbMediaType? MediaType,
    string? OriginalLanguage,
    DateOnly? ReleasedFrom,
    DateOnly? ReleasedTo,
    int Pages = 1);

public sealed record TmdbDiscoverResult(
    TmdbMediaType MediaType,
    int PagesFetched,
    int TotalResults,
    int Created,
    int Updated,
    int Unchanged,
    int NotFound,
    int Failed,
    IReadOnlyList<TmdbImportResult> Outcomes);

/// <param name="Country">ISO 3166-1 alpha-2 market, e.g. <c>IN</c>.</param>
/// <param name="Pages">Pages of each list (now playing and upcoming, 20 titles per page), 1..10.</param>
public sealed record TmdbTheatricalRequest(string? Country, int Pages = 2);

/// <param name="Country">ISO 3166-1 alpha-2 market, e.g. <c>IN</c>.</param>
/// <param name="Pages">Pages of each list (upcoming and recent digital releases in the country, 20 titles per page, most popular first), 1..10.</param>
public sealed record TmdbStreamingRequest(string? Country, int Pages = 3);


/// <summary>Why an import can't run yet, and what to set.</summary>
public sealed record ImportNotReady(string Title, string Detail);
