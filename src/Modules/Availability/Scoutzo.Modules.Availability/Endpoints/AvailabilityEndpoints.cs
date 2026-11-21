using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Availability.BusinessObjects;
using Scoutzo.Modules.Availability.Managers;
using Scoutzo.Modules.Availability.Contracts;
using Scoutzo.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Availability.Endpoints.Dtos;
using Scoutzo.Modules.Availability.Endpoints.Mappings;

namespace Scoutzo.Modules.Availability.Endpoints;

internal static class AvailabilityEndpoints
{
    public static IEndpointRouteBuilder MapAvailabilityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/availability").WithTags("Availability");

        group.MapGet("/items/{itemId:guid}", GetItemAvailability)
            .WithName("Availability_GetItem")
            .WithSummary("Lists where a title can be watched in a country (subscription, free, ads, rent, buy).")
            .WithDescription("An empty offers list means no known offers in that country. 404 means the title is unknown.");

        group.MapGet("/providers", GetProviders)
            .WithName("Availability_GetProviders")
            .WithSummary("Lists the streaming providers in a country and the access types they offer.");

        group.MapGet("/changes", GetChanges)
            .WithName("Availability_GetChanges")
            .WithSummary("Lists titles added to or leaving providers in a country.")
            .WithDescription("type: added | leaving (default both). since (yyyy-MM-dd) filters on the effective date and defaults to " +
                             "30 days ago, so upcoming departures are always included. Leaving-only lists are soonest first; otherwise newest first.");

        return endpoints;
    }

    private static async Task<Results<Ok<ItemAvailabilityDto>, NotFound, ValidationProblem>> GetItemAvailability(
        Guid itemId, string? country, IMarkets markets, AvailabilityManager availability, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var market = markets.ValidateCountry(country, errors);
        if (market is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await availability.GetItemAvailabilityAsync(itemId, market, cancellationToken) is { } result
            ? TypedResults.Ok(result.ToDto())
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<IReadOnlyList<ProviderDto>>, ValidationProblem>> GetProviders(
        string? country, IMarkets markets, AvailabilityManager availability, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var market = markets.ValidateCountry(country, errors);
        if (market is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok<IReadOnlyList<ProviderDto>>([.. (await availability.GetProvidersAsync(market, cancellationToken)).Select(p => p.ToDto())]);
    }

    private static async Task<Results<Ok<PagedResult<AvailabilityChangeDto>>, ValidationProblem>> GetChanges(
        IMarkets markets,
        AvailabilityManager availability,
        CancellationToken cancellationToken,
        string? country = null,
        DateOnly? since = null,
        string? type = null,
        int page = 1,
        int pageSize = Paging.DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>();
        var market = markets.ValidateCountry(country, errors);
        var changeType = QueryValues.ParseEnum<AvailabilityChangeType>(type, "type", errors);
        Paging.Validate(page, pageSize, errors);

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var query = new AvailabilityChangeQuery(market!, since, changeType, page, pageSize);
        return TypedResults.Ok((await availability.GetChangesAsync(query, cancellationToken)).Map(c => c.ToDto()));
    }
}
