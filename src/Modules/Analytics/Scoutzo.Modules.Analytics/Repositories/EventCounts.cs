using System.Collections.Concurrent;
using Scoutzo.Modules.Analytics.BusinessObjects;

namespace Scoutzo.Modules.Analytics.Repositories;

/// <summary>Where usage counts are kept.</summary>
internal interface IEventCounts
{
    DateTimeOffset Since { get; }

    void Add(UsageEvent usage);

    IReadOnlyList<UsageCount> All();
}

/// <summary>
/// Counts in this process's memory (lost on restart, one set per replica), like provider health. Nothing is written to
/// the database: a write per click would keep the serverless database awake. The lasting record is the log line the
/// manager writes per event. The vocabulary is fixed, so the number of distinct keys is bounded; a cap guards the
/// free-form provider slug.
/// </summary>
internal sealed class InMemoryEventCounts(TimeProvider time) : IEventCounts
{
    internal const int MaxKeys = 2000;

    private readonly ConcurrentDictionary<UsageEvent, long> counts = new();

    public DateTimeOffset Since { get; } = time.GetUtcNow();

    public void Add(UsageEvent usage)
    {
        if (counts.Count >= MaxKeys && !counts.ContainsKey(usage))
        {
            usage = usage with { Provider = "other" };
        }

        counts.AddOrUpdate(usage, 1, (_, n) => n + 1);
    }

    public IReadOnlyList<UsageCount> All() => [.. counts.Select(c => new UsageCount(c.Key, c.Value))];
}
