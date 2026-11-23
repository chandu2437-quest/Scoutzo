using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Which live data (events, showtimes, booking links, ticket prices) is switched on for a market, so pages show real data
/// where a licensed provider supplies it and an honest fallback everywhere else.
/// </summary>
internal sealed class LiveDataManager(ILiveDataCoverage coverage, IMarkets markets)
{
    public Dictionary<string, string[]> Validate(string? country) =>
        country is not null && markets.Find(country.Trim()) is not null
            ? []
            : new() { ["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."] };

    /// <summary>Call only after <see cref="Validate"/> returned no errors.</summary>
    public Task<LiveDataCoverage> GetCoverageAsync(string country, CancellationToken ct) =>
        coverage.GetCoverageAsync(markets.Find(country.Trim())!.Country, ct);
}
