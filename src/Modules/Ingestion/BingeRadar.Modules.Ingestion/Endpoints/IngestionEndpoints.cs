using BingeRadar.BuildingBlocks.Http;
using BingeRadar.BuildingBlocks.Markets;
using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.BuildingBlocks.Security;
using BingeRadar.Modules.Ingestion.Application;
using BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace BingeRadar.Modules.Ingestion.Endpoints;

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

        group.MapPost("/tmdb/discover", Discover)
            .WithName("Ingestion_DiscoverTmdb")
            .WithSummary("Imports the most popular TMDB titles matching the filters (20 per page).");

        return endpoints;
    }

    private static async Task<Results<Ok<TmdbImportResult>, ValidationProblem, ProblemHttpResult>> ImportOne(
        string mediaType,
        int tmdbId,
        TmdbImportService importer,
        IOptions<TmdbOptions> tmdb,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var type = QueryValues.ParseEnum<TmdbMediaType>(mediaType, "mediaType", errors);
        if (type is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (NotReady(tmdb.Value, configuration) is { } problem)
        {
            return problem;
        }

        return TypedResults.Ok(await importer.ImportAsync(type.Value, tmdbId, cancellationToken));
    }

    private static async Task<Results<Ok<TmdbDiscoverResult>, ValidationProblem, ProblemHttpResult>> Discover(
        TmdbDiscoverRequest request,
        TmdbImportService importer,
        IOptions<TmdbOptions> tmdb,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.MediaType is null)
        {
            errors["mediaType"] = ["mediaType is required: movie or tv."];
        }

        if (request.Pages is < 1 or > TmdbImportService.MaxDiscoverPages)
        {
            errors["pages"] = [$"pages must be between 1 and {TmdbImportService.MaxDiscoverPages}."];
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

        if (NotReady(tmdb.Value, configuration) is { } problem)
        {
            return problem;
        }

        try
        {
            return TypedResults.Ok(await importer.DiscoverAsync(request.MediaType!.Value, request, cancellationToken));
        }
        catch (HttpRequestException ex)
        {
            return TypedResults.Problem(
                title: "TMDB request failed",
                detail: ex.StatusCode is { } code ? $"TMDB responded with {(int)code}." : ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    private static async Task<Results<Ok<TmdbDiscoverResult>, ValidationProblem, ProblemHttpResult>> ImportTheatrical(
        TmdbTheatricalRequest request,
        TmdbImportService importer,
        IMarkets markets,
        IOptions<TmdbOptions> tmdb,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var country = markets.ValidateCountry(request.Country, errors);
        if (request.Pages is < 1 or > TmdbImportService.MaxTheatricalPages)
        {
            errors["pages"] = [$"pages must be between 1 and {TmdbImportService.MaxTheatricalPages}."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        if (NotReady(tmdb.Value, configuration) is { } problem)
        {
            return problem;
        }

        try
        {
            return TypedResults.Ok(await importer.ImportTheatricalAsync(country!, request.Pages, cancellationToken));
        }
        catch (HttpRequestException ex)
        {
            return TypedResults.Problem(
                title: "TMDB request failed",
                detail: ex.StatusCode is { } code ? $"TMDB responded with {(int)code}." : ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>503 when TMDB or the database is not configured, with what to set.</summary>
    private static ProblemHttpResult? NotReady(TmdbOptions tmdb, IConfiguration configuration)
    {
        if (!tmdb.IsConfigured)
        {
            return TypedResults.Problem(
                title: "TMDB is not configured",
                detail: "Set Tmdb:ReadAccessToken with dotnet user-secrets (or the Tmdb__ReadAccessToken environment variable).",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        if (!ModuleDatabase.IsConfigured(configuration))
        {
            return TypedResults.Problem(
                title: "No database configured",
                detail: $"Set ConnectionStrings:{ModuleDatabase.ConnectionStringName}; imports need SQL Server.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return null;
    }
}
