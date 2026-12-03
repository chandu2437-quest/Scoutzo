using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Ingestion.BusinessObjects;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.Tmdb;
using Scoutzo.Modules.Releases.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Ingestion.Managers;

/// <summary>
/// Fetches titles from TMDB and upserts them into the Catalog, and movie release dates into Releases,
/// through those modules' public contracts.
/// </summary>
internal sealed class TmdbImportManager(
    TmdbClient tmdb,
    IOptions<TmdbOptions> tmdbOptions,
    IConfiguration configuration,
    ICatalogImporter catalog,
    IReleaseImporter releases,
    IMarkets markets,
    TimeProvider clock,
    ILogger<TmdbImportManager> logger) : ITitleImporter
{
    public const int MaxTheatricalPages = 10;

    public const int MaxDiscoverPages = 20;

    public const int MaxStreamingPages = 10;

    /// <summary>How far back and ahead the streaming import looks: what "New on streaming" and "Coming to streaming" show.</summary>
    public const int StreamingDaysBack = 60;

    public const int StreamingDaysAhead = 90;

    /// <summary>What's missing before an import can run (TMDB credentials, a database), or null when ready.</summary>
    public ImportNotReady? CheckReady()
    {
        if (!tmdbOptions.Value.IsConfigured)
        {
            return new ImportNotReady(
                "TMDB is not configured",
                "Set Tmdb:ReadAccessToken with dotnet user-secrets (or the Tmdb__ReadAccessToken environment variable).");
        }

        if (!ModuleDatabase.IsConfigured(configuration))
        {
            return new ImportNotReady(
                "No database configured",
                $"Set ConnectionStrings:{ModuleDatabase.ConnectionStringName}; imports need SQL Server.");
        }

        return null;
    }

    /// <summary>
    /// A movie another provider knows by IMDb id (e.g. MovieGlu's now showing) that the catalog lacks: TMDB's find, then the
    /// usual import. Null when TMDB or the database isn't configured, TMDB doesn't know the id, or the import fails.
    /// </summary>
    public async Task<Guid?> ImportMovieByImdbAsync(string imdbId, CancellationToken cancellationToken)
    {
        if (CheckReady() is not null || !System.Text.RegularExpressions.Regex.IsMatch(imdbId, "^tt[0-9]{5,10}$"))
        {
            return null;
        }

        try
        {
            var ids = await tmdb.FindMovieByImdbAsync(imdbId, cancellationToken);
            if (ids.Count == 0)
            {
                return null;
            }

            var result = await ImportAsync(TmdbMediaType.Movie, ids[0], cancellationToken);
            return result.CatalogItemId;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Importing {ImdbId} from TMDB failed.", imdbId);
            return null;
        }
    }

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

    /// <summary>
    /// Imports the movies TMDB lists with a digital (streaming) release in a country, from
    /// <see cref="StreamingDaysBack"/> days ago to <see cref="StreamingDaysAhead"/> days ahead. Their per-country
    /// release dates come with each import, which is what the streaming calendars are built from; without this,
    /// a title gets its streaming date only if something else happens to re-import it after TMDB learns the date.
    /// </summary>
    /// <exception cref="HttpRequestException">A list page could not be fetched.</exception>
    public async Task<TmdbDiscoverResult> ImportStreamingAsync(string country, int pages, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var outcomes = new List<TmdbImportResult>();
        var seen = new HashSet<int>();
        var pagesFetched = 0;
        var totalResults = 0;

        // Upcoming and recent are fetched separately: lists are most popular first, and upcoming titles are the
        // less popular ones, so one combined list would fill its pages with what is already out.
        (DateOnly From, DateOnly To)[] windows =
        [
            (today, today.AddDays(StreamingDaysAhead)),
            (today.AddDays(-StreamingDaysBack), today.AddDays(-1)),
        ];
        foreach (var (from, to) in windows)
        {
            for (var page = 1; page <= pages; page++)
            {
                var results = await tmdb.GetDigitalReleasesAsync(country, from, to, page, cancellationToken);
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

        logger.LogInformation("TMDB streaming import for {Country} imported {Count} movies from {Pages} page(s)", country, outcomes.Count, pagesFetched);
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
