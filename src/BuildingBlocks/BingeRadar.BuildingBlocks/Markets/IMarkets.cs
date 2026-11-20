namespace BingeRadar.BuildingBlocks.Markets;

/// <summary>
/// The supported markets. Configuration first (<c>Markets</c> section); a reference-data module can replace this later.
/// </summary>
public interface IMarkets
{
    IReadOnlyList<Market> All { get; }

    /// <summary>Finds a market by country code, ignoring case.</summary>
    Market? Find(string? country);
}

internal sealed class ConfiguredMarkets(IReadOnlyList<Market> markets) : IMarkets
{
    public IReadOnlyList<Market> All { get; } = markets;

    public Market? Find(string? country) =>
        country is null ? null : All.FirstOrDefault(m => string.Equals(m.Country, country, StringComparison.OrdinalIgnoreCase));
}
