using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Discovery.Endpoints.Dtos;
using Scoutzo.Modules.Discovery.Endpoints.Mappings;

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

        group.MapGet("/places/kinds", PlaceKinds)
            .WithName("Discovery_PlaceKinds")
            .WithSummary("The cuisines and kinds of activity the Restaurants and Activities pages offer.");

        group.MapPost("/places/browse", BrowsePlaces)
            .WithName("Discovery_BrowsePlaces")
            .WithSummary("Restaurants (optionally one cuisine) or a kind of activity near the viewer or in an area.")
            .WithDescription("POST so the position never appears in URLs or logs; it is rounded to about 100 m and not stored. " +
                             "Without a kind, activities default to one that suits the local hour. Rate limited (paid provider).")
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

    private static async Task<Results<Ok<CombinationResponseDto>, NotFound, ValidationProblem>> Combination(
        CombinationRequestDto body, EveningPlanManager planner, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = await planner.ValidateAsync(request, cancellationToken);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await planner.PlanAsync(request, cancellationToken) is { } response ? TypedResults.Ok(response.ToDto()) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<PlaceExtras>, NotFound, ValidationProblem>> Extras(
        PlaceExtrasRequestDto body, NearbyPlacesManager places, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        if (string.IsNullOrWhiteSpace(request.PlaceId) || request.PlaceId.Length > 300)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["placeId"] = ["placeId (a place's externalId from /places) is required."] });
        }

        return await places.ExtrasAsync(request.PlaceId, cancellationToken) is { } extras ? TypedResults.Ok(extras) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<PlacePhotoResponseDto>, NotFound, ValidationProblem>> Photo(
        NearbyPlacesManager places, CancellationToken cancellationToken, string? name = null, int maxWidth = 480)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 1400 || maxWidth is < 100 or > 1600)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["name (a photo name from /places) and maxWidth 100–1600 are required."] });
        }

        return await places.PhotoAsync(name, maxWidth, cancellationToken) is { } uri
            ? TypedResults.Ok(new PlacePhotoResponseDto(uri))
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<NearbyPlacesResponseDto>, NotFound, ValidationProblem>> Places(
        NearbyPlacesRequestDto body, NearbyPlacesManager places, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = await places.ValidateAsync(request, cancellationToken);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await places.FindAsync(request, cancellationToken) is { } response ? TypedResults.Ok(response.ToDto()) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<RecommendResponseDto>, ValidationProblem>> Recommend(
        RecommendRequestDto body, RecommendationManager recommendations, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = await recommendations.ValidateAsync(request, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await recommendations.RecommendAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<HomePlacesResponseDto>, ValidationProblem>> HomePlaces(
        HomePlacesRequestDto body, HomePlacesManager home, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = home.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await home.GetAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Ok<PlaceKindsResponseDto>> PlaceKinds(BrowsePlacesManager browse, CancellationToken cancellationToken) =>
        TypedResults.Ok((await browse.GetKindsAsync(cancellationToken)).ToDto());

    private static async Task<Results<Ok<BrowsePlacesResponseDto>, ValidationProblem>> BrowsePlaces(
        BrowsePlacesRequestDto body, BrowsePlacesManager browse, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = await browse.ValidateAsync(request, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await browse.BrowseAsync(request, cancellationToken)).ToDto());
    }
}
