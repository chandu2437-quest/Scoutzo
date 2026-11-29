using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Travel.Endpoints.Dtos;
using Scoutzo.Modules.Travel.Endpoints.Mappings;
using Scoutzo.Modules.Travel.Managers;

namespace Scoutzo.Modules.Travel.Endpoints;

internal static class TravelEndpoints
{
    public static IEndpointRouteBuilder MapTravelEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/trips").WithTags("Trips");

        group.MapGet("/options", Options)
            .WithName("Trips_GetOptions")
            .WithSummary("What the trip controls offer in a country: currency, budget slider bounds, trip styles and ways to travel.");

        group.MapGet("/destinations", Destinations)
            .WithName("Trips_ListDestinations")
            .WithSummary("The destination catalogue for a country, optionally narrowed by name or region (for the From / To pickers).")
            .WithDescription("Editorial entries: where a place is, the kinds of trip it suits, usual length of stay and best months. No prices or availability.");

        group.MapPost("/discover", Discover)
            .WithName("Trips_Discover")
            .WithSummary("Destinations for a trip from a starting city: ranked candidates, near misses with their trade-offs and, with a destination, its outline.")
            .WithDescription("Hard limits first (drive time for the days, trip styles, fuel within budget), then a score (interests 30, usable time 20, " +
                             "season 15, evidence 10; budget fit is left out until stays are priced). Drive time and fuel are labelled estimates " +
                             "from straight-line distance; flights, trains, stays, food and activities are listed as missing, never as zero. " +
                             "The starting city is matched to the catalogue, otherwise looked up with the places provider (cached a day). Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        return endpoints;
    }

    private static Results<Ok<TripOptionsDto>, NotFound> Options(string? country, TripsManager trips) =>
        trips.Options((country ?? "").Trim().ToUpperInvariant()) is { } options ? TypedResults.Ok(options.ToDto()) : TypedResults.NotFound();

    private static async Task<Results<Ok<IReadOnlyList<DestinationDto>>, NotFound, ValidationProblem>> Destinations(
        string? country, string? q, TripsManager trips, CancellationToken cancellationToken)
    {
        var code = (country ?? "").Trim().ToUpperInvariant();
        if (q is { Length: > 60 })
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["q"] = ["q can be up to 60 characters."] });
        }

        if (trips.Options(code) is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok<IReadOnlyList<DestinationDto>>([.. (await trips.DestinationsAsync(code, q, cancellationToken)).Select(d => d.ToDto())]);
    }

    private static async Task<Results<Ok<TripDiscoverResponseDto>, ValidationProblem>> Discover(
        TripDiscoverRequestDto body, TripsManager trips, CancellationToken cancellationToken)
    {
        var query = body.ToModel();
        var errors = await trips.ValidateAsync(query, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await trips.DiscoverAsync(query, cancellationToken)).ToDto());
    }
}
