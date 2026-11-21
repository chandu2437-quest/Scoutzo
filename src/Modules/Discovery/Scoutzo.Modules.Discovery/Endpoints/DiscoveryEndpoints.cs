using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace Scoutzo.Modules.Discovery.Endpoints;

internal static class DiscoveryEndpoints
{
    public static IEndpointRouteBuilder MapDiscoveryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/discovery").WithTags("Discovery");

        group.MapPost("/recommend", Recommend)
            .WithName("Discovery_Recommend")
            .WithSummary("Ranks ideas for an occasion, with the reasons each one matches.")
            .WithDescription("Deterministic scoring: interests 35, occasion and time of day 20, budget 15, time available 15, " +
                             "who it suits 10, similarity to saved ideas 5 (signed in). Setting, who, budget and time are " +
                             "must-haves when given. Works signed out; signed in, saved ideas personalise the order.");

        group.MapPost("/home-places", HomePlaces)
            .WithName("Discovery_HomePlaces")
            .WithSummary("Home's food or things-to-do row: one places search chosen by local time and (signed in) recent searches and preferences.")
            .WithDescription("POST so the position never appears in URLs or logs; it is rounded to about 100 m and not stored. " +
                             "The web calls it only when the row scrolls into view. Rate limited (paid provider).")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/places", Places)
            .WithName("Discovery_Places")
            .WithSummary("Real places for an idea from the licensed places provider, with distances from the viewer's shared position.")
            .WithDescription("POST so the position never appears in URLs or logs; it is rounded to about 100 m and not stored. " +
                             "Without a configured provider, available is false and no places are returned. Rate limited (paid provider).")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/combination", Combination)
            .WithName("Discovery_Combination")
            .WithSummary("Real venue combinations for multi-step ideas (e.g. a restaurant near a cinema) with a suggested timeline.")
            .WithDescription("Travel times are estimated from distance; showtimes are not known and the response says so. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/places/extras", Extras)
            .WithName("Discovery_PlaceExtras")
            .WithSummary("Reviews, description and features of one place, fetched only when the viewer opens it (billed at a higher tier).")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapGet("/places/photo", Photo)
            .WithName("Discovery_PlacePhoto")
            .WithSummary("A short-lived image URL for a place photo returned by /places (the provider key never reaches browsers).")
            .RequireRateLimiting(RateLimitPolicies.Places);

        return endpoints;
    }

    private static async Task<Results<Ok<CombinationResponse>, NotFound, ValidationProblem>> Combination(
        CombinationRequest request, EveningPlanManager planner, CancellationToken cancellationToken)
    {
        var errors = await planner.ValidateAsync(request, cancellationToken);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await planner.PlanAsync(request, cancellationToken) is { } response ? TypedResults.Ok(response) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<PlaceExtras>, NotFound, ValidationProblem>> Extras(
        PlaceExtrasRequest request, NearbyPlacesManager places, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.PlaceId) || request.PlaceId.Length > 300)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["placeId"] = ["placeId (a place's externalId from /places) is required."] });
        }

        return await places.ExtrasAsync(request.PlaceId, cancellationToken) is { } extras ? TypedResults.Ok(extras) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<PlacePhotoResponse>, NotFound, ValidationProblem>> Photo(
        NearbyPlacesManager places, CancellationToken cancellationToken, string? name = null, int maxWidth = 480)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 1400 || maxWidth is < 100 or > 1600)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["name (a photo name from /places) and maxWidth 100–1600 are required."] });
        }

        return await places.PhotoAsync(name, maxWidth, cancellationToken) is { } uri
            ? TypedResults.Ok(new PlacePhotoResponse(uri))
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<NearbyPlacesResponse>, NotFound, ValidationProblem>> Places(
        NearbyPlacesRequest request, NearbyPlacesManager places, CancellationToken cancellationToken)
    {
        var errors = await places.ValidateAsync(request, cancellationToken);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await places.FindAsync(request, cancellationToken) is { } response ? TypedResults.Ok(response) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<RecommendResponse>, ValidationProblem>> Recommend(
        RecommendRequest request, RecommendationManager recommendations, CancellationToken cancellationToken)
    {
        var errors = await recommendations.ValidateAsync(request, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(await recommendations.RecommendAsync(request, cancellationToken));
    }

    private static async Task<Results<Ok<HomePlacesResponse>, ValidationProblem>> HomePlaces(
        HomePlacesRequest request, HomePlacesManager home, CancellationToken cancellationToken)
    {
        var errors = home.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(await home.GetAsync(request, cancellationToken));
    }
}
