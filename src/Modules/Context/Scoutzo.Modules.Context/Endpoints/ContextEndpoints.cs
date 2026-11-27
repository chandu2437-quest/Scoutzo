using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Context.BusinessObjects;
using Scoutzo.Modules.Context.Contracts;
using Scoutzo.Modules.Context.Endpoints.Dtos;
using Scoutzo.Modules.Context.Endpoints.Mappings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.FeatureManagement;

namespace Scoutzo.Modules.Context.Endpoints;

internal static class ContextEndpoints
{
    public static IEndpointRouteBuilder MapContextEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/context").WithTags("Context");

        group.MapGet("/season", Season)
            .WithName("Context_GetSeason")
            .WithSummary("Upcoming holidays, long weekends and today's seasonal campaign for a country and state, in the viewer's time zone.")
            .WithDescription("country: ISO 3166-1 alpha-2. region: state code without the country (TX, TG). timeZone: IANA zone " +
                             "that decides today (default: the country's main zone). Every holiday names its source.");
        group.MapGet("/features", Features)
            .WithName("Context_GetFeatures")
            .WithSummary("Which V3 screens are switched on (FeatureManagement:V3.*), so the web shows new screens only when ready.");
        return endpoints;
    }

    private static async Task<Ok<FeaturesDto>> Features(IFeatureManager features) =>
        TypedResults.Ok(new FeaturesDto(
            await features.IsEnabledAsync(V3Features.Workspaces),
            await features.IsEnabledAsync(V3Features.SeasonalHome),
            await features.IsEnabledAsync(V3Features.Trips)));

    private static async Task<Results<Ok<SeasonResponseDto>, ValidationProblem>> Season(string? country, string? region, string? timeZone,
        IMarkets markets, ISeasonalContext season, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var code = markets.ValidateCountry(country, errors);
        if (region is { Length: > 0 } && (region.Length > 3 || !region.All(char.IsAsciiLetterOrDigit)))
        {
            errors["region"] = ["region must be a state code such as TX or TG."];
        }

        if (code is null || errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await season.GetSeasonAsync(new SeasonQuery(code, region?.ToUpperInvariant(), timeZone), cancellationToken);
        return TypedResults.Ok(result.ToDto());
    }
}
