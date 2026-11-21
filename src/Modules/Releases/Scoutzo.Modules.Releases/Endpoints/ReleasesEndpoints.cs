using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Releases.BusinessObjects;
using Scoutzo.Modules.Releases.Managers;
using Scoutzo.Modules.Releases.Contracts;
using Scoutzo.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Releases.Endpoints.Dtos;
using Scoutzo.Modules.Releases.Endpoints.Mappings;

namespace Scoutzo.Modules.Releases.Endpoints;

internal static class ReleasesEndpoints
{
    /// <summary>Longest calendar window one request may cover.</summary>
    private const int MaxWindowDays = 366;

    public static IEndpointRouteBuilder MapReleasesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/releases").WithTags("Releases");

        group.MapGet("/calendar", GetCalendar)
            .WithName("Releases_GetCalendar")
            .WithSummary("Lists theatrical and OTT releases in a country between two dates.")
            .WithDescription("channel: theatrical | ott (default both). from/to: yyyy-MM-dd, inclusive, at most 366 days apart " +
                             "(default: today to 60 days ahead). order: asc (soonest first, default) | desc. language: ISO 639-1. " +
                             "One entry per title and channel. confidence is confirmed once the date has passed, tentative before.");

        group.MapGet("/items/{itemId:guid}", GetItemReleases)
            .WithName("Releases_GetItem")
            .WithSummary("Lists all known release events of one title in a country.");

        return endpoints;
    }

    private static async Task<Results<Ok<PagedResult<ReleaseCalendarEntryDto>>, ValidationProblem>> GetCalendar(
        IMarkets markets,
        ReleasesManager releases,
        TimeProvider time,
        CancellationToken cancellationToken,
        string? country = null,
        string? channel = null,
        DateOnly? from = null,
        DateOnly? to = null,
        string? language = null,
        string? order = null,
        int page = 1,
        int pageSize = Paging.DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>();
        var market = markets.ValidateCountry(country, errors);
        var releaseChannel = QueryValues.ParseEnum<ReleaseChannel>(channel, "channel", errors);
        var releaseOrder = QueryValues.ParseEnum<ReleaseOrder>(order, "order", errors) ?? ReleaseOrder.Asc;
        Paging.Validate(page, pageSize, errors);

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var start = from ?? today;
        var end = to ?? start.AddDays(60);
        if (start > end)
        {
            errors["from"] = ["from must not be after to."];
        }
        else if (end.DayNumber - start.DayNumber > MaxWindowDays)
        {
            errors["to"] = [$"from and to must be at most {MaxWindowDays} days apart."];
        }

        if (language is not null && (language.Length != 2 || !language.All(char.IsAsciiLetterLower)))
        {
            errors["language"] = ["language must be a lowercase ISO 639-1 code, e.g. te, hi, ko, en."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var query = new ReleaseCalendarQuery(market!, releaseChannel, start, end, language, releaseOrder, page, pageSize);
        return TypedResults.Ok((await releases.GetCalendarAsync(query, cancellationToken)).Map(e => e.ToDto()));
    }

    private static async Task<Results<Ok<ItemReleasesDto>, ValidationProblem>> GetItemReleases(
        Guid itemId, string? country, IMarkets markets, ReleasesManager releases, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var market = markets.ValidateCountry(country, errors);
        if (market is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok((await releases.GetItemReleasesAsync(itemId, market, cancellationToken)).ToDto());
    }
}
