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

        group.MapPost("/itinerary", Itinerary)
            .WithName("Trips_Itinerary")
            .WithSummary("A day-by-day itinerary for one destination: the journey out and back, a stay, meals and things to see with times, and a cost breakdown.")
            .WithDescription("Real places from the places provider (four searches per destination, kept in memory a few minutes), placed only where " +
                             "their regular hours cover the slot; unknown hours are marked unverified. The traveller's picks (choices: slot → place id) " +
                             "are never moved; send them again to replace or lock a stop, or to change the stay. Nothing is stored. Costs: fuel is an " +
                             "estimate, meals use the provider's published price ranges, everything else is notPriced (never zero). No availability " +
                             "is checked and nothing is booked. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/fares", Fares)
            .WithName("Trips_Fares")
            .WithSummary("Flight fares between two airports for a trip's dates: the cheapest few the price provider found, for one adult.")
            .WithDescription("Asked for only when a traveller taps for fares: each new search is a billed provider request (answers are kept " +
                             "for hours). available: false means no prices can be shown (no provider for the country, its allowance is used " +
                             "up, or it failed). Fares are the provider's, with their source and the time they were fetched; they change " +
                             "often, nothing is booked here and nothing is stored. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/stay-prices", StayPrices)
            .WithName("Trips_StayPrices")
            .WithSummary("Nightly hotel prices in a destination for a stay: what the price provider found, with who sells each price.")
            .WithDescription("Asked for only when a traveller taps for prices: each new search is a billed provider request (answers are kept " +
                             "for hours). available: false means no prices can be shown. Prices are the provider's lowest nightly price per " +
                             "hotel, usually before taxes (see priceNote); nothing is booked here and nothing is stored. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        return endpoints;
    }

    private static async Task<Results<Ok<TripItineraryResponseDto>, ValidationProblem>> Itinerary(
        TripItineraryRequestDto body, ItineraryManager itineraries, CancellationToken cancellationToken)
    {
        var query = body.ToModel();
        var errors = await itineraries.ValidateAsync(query, cancellationToken);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await itineraries.PlanAsync(query, cancellationToken) is { } itinerary
            ? TypedResults.Ok(itinerary.ToDto())
            : TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["origin.city"] = ["We couldn't place the starting city. Choose one from the list."] });
    }

    private static async Task<Results<Ok<TripFaresResponseDto>, ValidationProblem>> Fares(
        TripFaresRequestDto body, TripPricesManager prices, CancellationToken cancellationToken)
    {
        var query = body.ToModel();
        var errors = prices.Validate(query);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await prices.FaresAsync(query, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<TripStayPricesResponseDto>, ValidationProblem>> StayPrices(
        TripStayPricesRequestDto body, TripPricesManager prices, CancellationToken cancellationToken)
    {
        var query = body.ToModel();
        var errors = await prices.ValidateAsync(query, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await prices.StayPricesAsync(query, cancellationToken)).ToDto());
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
