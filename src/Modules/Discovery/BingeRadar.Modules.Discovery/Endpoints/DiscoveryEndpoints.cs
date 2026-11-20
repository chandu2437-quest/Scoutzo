using BingeRadar.Modules.Discovery.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace BingeRadar.Modules.Discovery.Endpoints;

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

        return endpoints;
    }

    private static async Task<Results<Ok<RecommendResponse>, ValidationProblem>> Recommend(
        RecommendRequest request, RecommendationService recommendations, CancellationToken cancellationToken)
    {
        var errors = recommendations.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(await recommendations.RecommendAsync(request, cancellationToken));
    }
}
