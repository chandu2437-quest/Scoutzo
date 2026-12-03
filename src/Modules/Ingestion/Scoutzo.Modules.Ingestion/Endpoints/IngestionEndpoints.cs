using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Ingestion.BusinessObjects;
using Scoutzo.Modules.Ingestion.Managers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Ingestion.Endpoints.Dtos;
using Scoutzo.Modules.Ingestion.Endpoints.Mappings;

namespace Scoutzo.Modules.Ingestion.Endpoints;

internal static class IngestionEndpoints
{
    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin/ingestion")
            .WithTags("Admin: Ingestion")
            .RequireAdminKey();

        group.MapPost("/tmdb/{mediaType}/{tmdbId:int:min(1)}", ImportOne)
            .WithName("Ingestion_ImportTmdbTitle")
            .WithSummary("Imports (or refreshes) one TMDB movie or TV show into the catalog.")
            .WithDescription("mediaType: movie | tv. Re-importing unchanged data returns status 'unchanged'.");

        group.MapPost("/tmdb/theatrical", ImportTheatrical)
            .WithName("Ingestion_ImportTmdbTheatrical")
            .WithSummary("Imports the movies now playing and coming soon to cinemas in a country, with their release dates.");

        group.MapPost("/tmdb/streaming", ImportStreaming)
            .WithName("Ingestion_ImportTmdbStreaming")
            .WithSummary("Imports the movies with a recent or upcoming digital (streaming) release date in a country, with their release dates.");

        group.MapPost("/tmdb/discover", Discover)
            .WithName("Ingestion_DiscoverTmdb")
            .WithSummary("Imports the most popular TMDB titles matching the filters (20 per page).");

        return endpoints;
    }

    private static async Task<Results<Ok<TmdbImportResultDto>, ValidationProblem, ProblemHttpResult>> ImportOne(
        string mediaType,
        int tmdbId,
        TmdbImportManager importer,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var type = QueryValues.ParseEnum<TmdbMediaType>(mediaType, "mediaType", errors);
        if (type is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (NotReady(importer) is { } problem)
        {
            return problem;
        }

        return TypedResults.Ok((await importer.ImportAsync(type.Value, tmdbId, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<TmdbDiscoverResultDto>, ValidationProblem, ProblemHttpResult>> Discover(
        TmdbDiscoverRequestDto body,
        TmdbImportManager importer,
        CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = new Dictionary<string, string[]>();
        if (request.MediaType is null)
        {
            errors["mediaType"] = ["mediaType is required: movie or tv."];
        }

        if (request.Pages is < 1 or > TmdbImportManager.MaxDiscoverPages)
        {
            errors["pages"] = [$"pages must be between 1 and {TmdbImportManager.MaxDiscoverPages}."];
        }

        if (request.OriginalLanguage is { } language && (language.Length != 2 || !language.All(char.IsAsciiLetterLower)))
        {
            errors["originalLanguage"] = ["originalLanguage must be a lowercase ISO 639-1 code, e.g. te, hi, ko, en."];
        }

        if (request.ReleasedFrom > request.ReleasedTo)
        {
            errors["releasedFrom"] = ["releasedFrom must not be after releasedTo."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (NotReady(importer) is { } problem)
        {
            return problem;
        }

        try
        {
            return TypedResults.Ok((await importer.DiscoverAsync(request.MediaType!.Value, request, cancellationToken)).ToDto());
        }
        catch (HttpRequestException ex)
        {
            return TypedResults.Problem(
                title: "TMDB request failed",
                detail: ex.StatusCode is { } code ? $"TMDB responded with {(int)code}." : ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<TmdbDiscoverResultDto>, ValidationProblem, ProblemHttpResult>> ImportTheatrical(
        TmdbTheatricalRequestDto body,
        TmdbImportManager importer,
        IMarkets markets,
        CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = new Dictionary<string, string[]>();
        var country = markets.ValidateCountry(request.Country, errors);
        if (request.Pages is < 1 or > TmdbImportManager.MaxTheatricalPages)
        {
            errors["pages"] = [$"pages must be between 1 and {TmdbImportManager.MaxTheatricalPages}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (NotReady(importer) is { } problem)
        {
            return problem;
        }

        try
        {
            return TypedResults.Ok((await importer.ImportTheatricalAsync(country!, request.Pages, cancellationToken)).ToDto());
        }
        catch (HttpRequestException ex)
        {
            return TypedResults.Problem(
                title: "TMDB request failed",
                detail: ex.StatusCode is { } code ? $"TMDB responded with {(int)code}." : ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<TmdbDiscoverResultDto>, ValidationProblem, ProblemHttpResult>> ImportStreaming(
        TmdbStreamingRequestDto body,
        TmdbImportManager importer,
        IMarkets markets,
        CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = new Dictionary<string, string[]>();
        var country = markets.ValidateCountry(request.Country, errors);
        if (request.Pages is < 1 or > TmdbImportManager.MaxStreamingPages)
        {
            errors["pages"] = [$"pages must be between 1 and {TmdbImportManager.MaxStreamingPages}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (NotReady(importer) is { } problem)
        {
            return problem;
        }

        try
        {
            return TypedResults.Ok((await importer.ImportStreamingAsync(country!, request.Pages, cancellationToken)).ToDto());
        }
        catch (HttpRequestException ex)
        {
            return TypedResults.Problem(
                title: "TMDB request failed",
                detail: ex.StatusCode is { } code ? $"TMDB responded with {(int)code}." : ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>503 when an import can't run yet (TMDB or the database not configured), with what to set.</summary>
    private static ProblemHttpResult? NotReady(TmdbImportManager importer) =>
        importer.CheckReady() is { } missing
            ? TypedResults.Problem(title: missing.Title, detail: missing.Detail, statusCode: StatusCodes.Status503ServiceUnavailable)
            : null;
}
