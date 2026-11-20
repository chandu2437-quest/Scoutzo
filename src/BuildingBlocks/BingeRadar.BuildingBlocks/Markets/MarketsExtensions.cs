using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.BuildingBlocks.Markets;

public static class MarketsExtensions
{
    public const string SectionName = "Markets";

    /// <summary>Registers <see cref="IMarkets"/> from the <c>Markets</c> configuration section. Fails fast on bad config.</summary>
    public static IServiceCollection AddBingeRadarMarkets(this IServiceCollection services, IConfiguration configuration)
    {
        var entries = configuration.GetSection(SectionName).Get<List<MarketOptions>>() ?? [];
        var markets = entries.Select(e => e.ToMarket()).ToList();

        if (markets.Count == 0)
        {
            throw new InvalidOperationException($"Configuration section '{SectionName}' must list at least one market.");
        }

        var duplicate = markets.GroupBy(m => m.Country).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Market '{duplicate.Key}' is configured more than once.");
        }

        services.AddSingleton<IMarkets>(new ConfiguredMarkets(markets));
        return services;
    }

    /// <summary>Maps <c>GET /api/markets</c>.</summary>
    public static IEndpointRouteBuilder MapMarketsEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/markets", (IMarkets markets) => TypedResults.Ok(markets.All))
            .WithTags("Reference")
            .WithName("Reference_GetMarkets")
            .WithSummary("Lists the supported markets (countries) and their focus languages.");
        return endpoints;
    }

    /// <summary>
    /// Validates a required <c>country</c> query value against the supported markets and returns the
    /// canonical (upper-case) code, or adds an error to <paramref name="errors"/> and returns null.
    /// </summary>
    public static string? ValidateCountry(this IMarkets markets, string? country, IDictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(country))
        {
            errors["country"] = ["country is required (ISO 3166-1 alpha-2, e.g. US, IN)."];
            return null;
        }

        var market = markets.Find(country.Trim());
        if (market is null)
        {
            errors["country"] = [$"country must be a supported market: {string.Join(", ", markets.All.Select(m => m.Country))}."];
            return null;
        }

        return market.Country;
    }

    private sealed class MarketOptions
    {
        public string Country { get; set; } = "";
        public string Name { get; set; } = "";
        public List<string> Languages { get; set; } = [];

        public Market ToMarket()
        {
            if (Country.Length != 2 || !Country.All(char.IsAsciiLetter))
            {
                throw new InvalidOperationException($"Market country '{Country}' must be an ISO 3166-1 alpha-2 code.");
            }

            return new Market(Country.ToUpperInvariant(), Name, [.. Languages.Select(l => l.ToLowerInvariant())]);
        }
    }
}
