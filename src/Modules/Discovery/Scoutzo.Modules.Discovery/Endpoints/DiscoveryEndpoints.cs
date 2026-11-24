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

        group.MapPost("/generate", Generate)
            .WithName("Discovery_Generate")
            .WithSummary("Composes up to three real plans for an experience template: open venues, real screenings, travel times and weather.")
            .WithDescription("Fixed-time anchors first (screenings), venues open for their whole slot, travel from the routing provider " +
                             "(or labelled estimates), template rules and the forecast. status = ideaOnly (with missing capabilities) when " +
                             "live data is missing; prices are never invented. Nothing is stored. POST: the position is rounded, not kept. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/replace-step", ReplaceStep)
            .WithName("Discovery_ReplaceStep")
            .WithSummary("Other venues for one step of a generated plan, timed to fit between the other stops, which stay exactly as they are.")
            .WithDescription("Stateless: send the plan's stops (times and positions) and the step to change. Up to five venues near the " +
                             "neighbouring stops, each open for its whole slot, with travel in and out (the arrival buffer before a " +
                             "screening). Locked stops never move; when nothing fits, note says why. Nothing is stored. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/weather", Weather)
            .WithName("Discovery_Weather")
            .WithSummary("Weather now for the viewer's city or position: conditions, rain in the next hours, sunset, air quality, official warnings and one suggestion.")
            .WithDescription("Same body as /context. Warnings (e.g. Flood Watch) are relayed as issued. Forecasts are cached an hour " +
                             "per area. supported = false without a weather provider. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/context", Context)
            .WithName("Discovery_Context")
            .WithSummary("Resolves where and when to plan: the city's id and centre (or the viewer's rounded position), IANA zone, local date and time, currency and distance unit.")
            .WithDescription("POST so the position never appears in URLs or logs; it is rounded and not stored. Precedence: the browser's " +
                             "zone, else the state's main zone, else the country's. A city lookup is cached for a day. Rate limited.")
            .RequireRateLimiting(RateLimitPolicies.Places);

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

        group.MapGet("/live-data", LiveData)
            .WithName("Discovery_LiveData")
            .WithSummary("Which live data (events, showtimes, booking links, ticket prices) a licensed provider supplies in a country.")
            .WithDescription("Unsupported capabilities are listed with supported = false and no provider; pages then show their " +
                             "fallback (e.g. cinemas without showtimes) instead of anything invented.");

        group.MapPost("/now-showing", NowShowing)
            .WithName("Discovery_NowShowing")
            .WithSummary("Movies showing at cinemas near the viewer (or in their city), from the licensed showtimes provider, as catalog titles.")
            .WithDescription("Most popular first, as the provider lists them; matched by IMDb id, missing ones imported from TMDB " +
                             "(a few per request). supported = false without a provider. The web puts these ahead of TMDB's " +
                             "release-date list. Rate limited (paid provider).")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/showtimes", Showtimes)
            .WithName("Discovery_Showtimes")
            .WithSummary("Cinemas showing a movie near the viewer (or in their city) on a date, grouped by format, nearest first.")
            .WithDescription("POST so the position never appears in URLs or logs; it is rounded to about 100 m and not stored. " +
                             "From the licensed showtimes provider for the country; supported = false when there is none. " +
                             "No ticket prices (the provider's showtimes have none). Rate limited (paid provider).")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/showtimes/booking-link", BookingLink)
            .WithName("Discovery_ShowtimeBookingLink")
            .WithSummary("The provider's booking page for one screening, checked now: an https link, or a note when there is none.")
            .WithDescription("Opening the link never records a purchase. Rate limited (paid provider).")
            .RequireRateLimiting(RateLimitPolicies.Places);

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

    private static async Task<Results<Ok<LiveDataCoverageDto>, ValidationProblem>> LiveData(
        string? country, LiveDataManager liveData, CancellationToken cancellationToken)
    {
        var errors = liveData.Validate(country);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await liveData.GetCoverageAsync(country!, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<ShowtimesResponseDto>, ValidationProblem>> Showtimes(
        ShowtimesRequestDto body, ShowtimesManager showtimes, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = showtimes.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await showtimes.SearchAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<BookingLinkResponseDto>, ValidationProblem>> BookingLink(
        BookingLinkRequestDto body, ShowtimesManager showtimes, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = showtimes.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await showtimes.BookingLinkAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<NowShowingResponseDto>, ValidationProblem>> NowShowing(
        NowShowingRequestDto body, NowShowingManager nowShowing, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = nowShowing.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await nowShowing.GetAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<ExperienceContextDto>, ValidationProblem>> Context(
        ContextRequestDto body, ExperienceContextManager context, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = context.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await context.ResolveAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<WeatherNowDto>, ValidationProblem>> Weather(
        ContextRequestDto body, WeatherNowManager weather, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = weather.Validate(request);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await weather.GetAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<GenerateResponseDto>, ValidationProblem>> Generate(
        GenerateRequestDto body, ExperienceComposer composer, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = await composer.ValidateAsync(request, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await composer.GenerateAsync(request, cancellationToken)).ToDto());
    }

    private static async Task<Results<Ok<ReplaceStepResponseDto>, ValidationProblem>> ReplaceStep(
        ReplaceStepRequestDto body, ExperienceComposer composer, CancellationToken cancellationToken)
    {
        var request = body.ToModel();
        var errors = await composer.ValidateReplaceAsync(request, cancellationToken);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok((await composer.ReplaceAsync(request, cancellationToken)).ToDto());
    }
}
