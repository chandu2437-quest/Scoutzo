using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

namespace Scoutzo.Modules.Ingestion.Managers;

/// <summary>
/// Resolves live-data providers by country, licence, priority and feature flag (spec v1.1 §5 "Registry and isolation").
/// With no adapters registered (today) every capability is unsupported everywhere, so pages show their honest fallbacks.
/// </summary>
internal sealed class LiveDataRegistry(
    IEnumerable<ILiveDataSource> sources,
    IOptions<LiveDataOptions> options,
    IFeatureManager features) : ILiveDataCoverage
{
    public static string FlagFor(string providerId) => $"LiveData.{providerId}";

    public async Task<LiveDataCoverage> GetCoverageAsync(string country, CancellationToken cancellationToken)
    {
        var usable = await UsableAsync(country);
        return new LiveDataCoverage(
            country.ToUpperInvariant(),
            [.. Enum.GetValues<LiveDataCapability>().Select(capability =>
                usable.FirstOrDefault(s => s.Capabilities.Contains(capability)) is { } source
                    ? new LiveDataSupport(capability, true, source.Name, source.Attribution)
                    : new LiveDataSupport(capability, false, null, null))]);
    }

    /// <summary>The provider to use for one capability in a country, or null (the caller returns a typed "unsupported").</summary>
    public async Task<ILiveDataSource?> ResolveAsync(string country, LiveDataCapability capability) =>
        (await UsableAsync(country)).FirstOrDefault(s => s.Capabilities.Contains(capability));

    /// <summary>Configured, flagged on and licensed for the country, best priority first.</summary>
    private async Task<List<ILiveDataSource>> UsableAsync(string country)
    {
        var usable = new List<(ILiveDataSource Source, int Priority)>();
        foreach (var source in sources)
        {
            if (!source.IsConfiguredFor(country)
                || !options.Value.Providers.TryGetValue(source.Id, out var policy)
                || !policy.Countries.Contains(country, StringComparer.OrdinalIgnoreCase)
                || !await features.IsEnabledAsync(FlagFor(source.Id)))
            {
                continue;
            }

            usable.Add((source, policy.Priority));
        }

        return [.. usable.OrderBy(u => u.Priority).ThenBy(u => u.Source.Id, StringComparer.Ordinal).Select(u => u.Source)];
    }
}
