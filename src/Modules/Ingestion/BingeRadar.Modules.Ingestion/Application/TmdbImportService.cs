using BingeRadar.BuildingBlocks.Markets;
using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;
using BingeRadar.Modules.Releases.Contracts;
using Microsoft.Extensions.Logging;

namespace BingeRadar.Modules.Ingestion.Application;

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

/// <summary>
/// Fetches titles from TMDB and upserts them into the Catalog, and movie release dates into Releases,
/// through those modules' public contracts.
/// </summary>
internal sealed class TmdbImportService(
    TmdbClient tmdb,
    ICatalogImporter catalog,
    IReleaseImporter releases,
    IMarkets markets,
    ILogger<TmdbImportService> logger)
{
    public const int MaxTheatricalPages = 10;

    public const int MaxDiscoverPages = 20;

    public async Task<TmdbImportResult> ImportAsync(TmdbMediaType mediaType, int tmdbId, CancellationToken cancellationToken)
    {
        try
        {
            TmdbMovie? movie = null;
            ImportedCatalogItem? item;
            if (mediaType == TmdbMediaType.Movie)
            {
                movie = await tmdb.GetMovieAsync(tmdbId, cancellationToken);
                item = movie is null ? null : TmdbMapper.ToImport(movie);
            }
            else
            {
                item = await tmdb.GetTvAsync(tmdbId, cancellationToken) is { } tv ? TmdbMapper.ToImport(tv) : null;
            }

            if (item is null)
            {
                return new TmdbImportResult(tmdbId, mediaType, null, TmdbImportStatus.NotFound);
            }

            var result = await catalog.UpsertAsync(item, cancellationToken);
            if (movie is not null)
            {
                var countries = markets.All.Select(m => m.Country).ToHashSet();
                await releases.ReplaceAsync(result.ItemId, TmdbMapper.Source, TmdbMapper.ToReleases(movie, countries), cancellationToken);
            }

            var status = result.Outcome switch
            {
                CatalogImportOutcome.Created => TmdbImportStatus.Created,
                CatalogImportOutcome.Updated => TmdbImportStatus.Updated,
                _ => TmdbImportStatus.Unchanged,
            };
            return new TmdbImportResult(tmdbId, mediaType, result.ItemId, status);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "TMDB import of {MediaType} {TmdbId} failed", mediaType, tmdbId);
            return new TmdbImportResult(tmdbId, mediaType, null, TmdbImportStatus.Failed);
        }
    }

    /// <summary>
    /// Imports the movies TMDB lists as now playing and upcoming in a country's cinemas. Their per-country
    /// release dates come with each import, which is what the theatrical calendars are built from.
    /// </summary>
    /// <exception cref="HttpRequestException">A list page could not be fetched.</exception>
    public async Task<TmdbDiscoverResult> ImportTheatricalAsync(string country, int pages, CancellationToken cancellationToken)
    {
        var outcomes = new List<TmdbImportResult>();
        var seen = new HashSet<int>();
        var pagesFetched = 0;
        var totalResults = 0;

        foreach (var list in new[] { TmdbMovieList.NowPlaying, TmdbMovieList.Upcoming })
        {
            for (var page = 1; page <= pages; page++)
            {
                var results = await tmdb.GetMovieListAsync(list, country, page, cancellationToken);
                pagesFetched++;
                totalResults += page == 1 ? results.TotalResults : 0;
                foreach (var result in results.Results.Where(r => seen.Add(r.Id)))
                {
                    outcomes.Add(await ImportAsync(TmdbMediaType.Movie, result.Id, cancellationToken));
                }

                if (page >= results.TotalPages)
                {
                    break;
                }
            }
        }

        logger.LogInformation("TMDB theatrical import for {Country} imported {Count} movies from {Pages} page(s)", country, outcomes.Count, pagesFetched);
        return Summarize(TmdbMediaType.Movie, pagesFetched, totalResults, outcomes);
    }

    /// <summary>Imports the most popular titles matching the filters, one TMDB page at a time.</summary>
    /// <exception cref="HttpRequestException">A discover page could not be fetched.</exception>
    public async Task<TmdbDiscoverResult> DiscoverAsync(
        TmdbMediaType mediaType, TmdbDiscoverRequest request, CancellationToken cancellationToken)
    {
        var outcomes = new List<TmdbImportResult>();
        var pagesFetched = 0;
        var totalResults = 0;

        for (var page = 1; page <= request.Pages; page++)
        {
            var results = await tmdb.DiscoverAsync(
                mediaType == TmdbMediaType.Tv, request.OriginalLanguage, request.ReleasedFrom, request.ReleasedTo, page, cancellationToken);
            pagesFetched++;
            totalResults = results.TotalResults;

            // Sequential on purpose: keeps well inside TMDB rate limits and avoids racing on new genre terms.
            foreach (var result in results.Results)
            {
                outcomes.Add(await ImportAsync(mediaType, result.Id, cancellationToken));
            }

            if (page >= results.TotalPages)
            {
                break;
            }
        }

        logger.LogInformation("TMDB discover {MediaType} ({Language}) imported {Count} titles from {Pages} page(s)",
            mediaType, request.OriginalLanguage ?? "any language", outcomes.Count, pagesFetched);

        return Summarize(mediaType, pagesFetched, totalResults, outcomes);
    }

    private static TmdbDiscoverResult Summarize(
        TmdbMediaType mediaType, int pagesFetched, int totalResults, List<TmdbImportResult> outcomes)
    {
        return new TmdbDiscoverResult(
            mediaType,
            pagesFetched,
            totalResults,
            Count(TmdbImportStatus.Created),
            Count(TmdbImportStatus.Updated),
            Count(TmdbImportStatus.Unchanged),
            Count(TmdbImportStatus.NotFound),
            Count(TmdbImportStatus.Failed),
            outcomes);

        int Count(TmdbImportStatus status) => outcomes.Count(o => o.Status == status);
    }
}
