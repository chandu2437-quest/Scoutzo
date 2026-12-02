using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Analytics.BusinessObjects;
using Scoutzo.Modules.Analytics.Repositories;

namespace Scoutzo.Modules.Analytics.Managers;

/// <summary>
/// Records anonymous usage events: checks each against the fixed vocabulary, counts it and writes one log line
/// ("usage outbound_click trips hotel booking-com US"). The log line is the lasting record (queryable in the log
/// workspace); the counts answer the admin summary since this process started.
/// </summary>
internal sealed partial class UsageManager(IEventCounts counts, IMarkets markets, IFeatureManager features, ILogger<UsageManager> logger)
{
    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Slug();

    /// <summary>What is wrong with the event, by field; empty when it can be recorded.</summary>
    public Dictionary<string, string[]> Validate(UsageEvent usage)
    {
        var errors = new Dictionary<string, string[]>();
        if (!UsageEvents.Names.Contains(usage.Name))
        {
            errors["name"] = [$"name must be one of: {string.Join(", ", UsageEvents.Names)}."];
        }

        if (!UsageEvents.Surfaces.Contains(usage.Surface))
        {
            errors["surface"] = [$"surface must be one of: {string.Join(", ", UsageEvents.Surfaces)}."];
        }

        var outbound = usage.Name == UsageEvents.OutboundClick;
        if (outbound && (usage.Target is null || !UsageEvents.Targets.Contains(usage.Target)))
        {
            errors["target"] = [$"An outbound click needs a target, one of: {string.Join(", ", UsageEvents.Targets)}."];
        }
        else if (!outbound && usage.Target is not null)
        {
            errors["target"] = ["Only an outbound click has a target."];
        }

        if (usage.Provider is { } provider && (!outbound || provider.Length > 40 || !Slug().IsMatch(provider)))
        {
            errors["provider"] = ["provider is for outbound clicks: a slug of lowercase letters, digits and hyphens, at most 40 characters."];
        }

        if (usage.Country is { } country && markets.All.All(m => m.Country != country))
        {
            errors["country"] = [$"country must be one of: {string.Join(", ", markets.All.Select(m => m.Country))}."];
        }

        return errors;
    }

    /// <summary>Counts a valid event and logs it. Does nothing while the flag is off.</summary>
    public async Task RecordAsync(UsageEvent usage)
    {
        if (!await features.IsEnabledAsync(UsageEvents.Flag))
        {
            return;
        }

        counts.Add(usage);
        logger.LogInformation("usage {Name} {Surface} {Target} {Provider} {Country}",
            usage.Name, usage.Surface, usage.Target ?? "-", usage.Provider ?? "-", usage.Country ?? "-");
    }

    public UsageSummary Summary()
    {
        var all = counts.All();
        return new UsageSummary(counts.Since, all.Sum(c => c.Count),
        [
            .. all.OrderByDescending(c => c.Count).ThenBy(c => c.Event.Name, StringComparer.Ordinal).ThenBy(c => c.Event.Surface, StringComparer.Ordinal)
                .ThenBy(c => c.Event.Target, StringComparer.Ordinal).ThenBy(c => c.Event.Provider, StringComparer.Ordinal).ThenBy(c => c.Event.Country, StringComparer.Ordinal),
        ]);
    }
}
