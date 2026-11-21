using Scoutzo.Modules.Releases.BusinessObjects;
using Scoutzo.Modules.Releases.Contracts;

namespace Scoutzo.Modules.Releases.Repositories;

/// <summary>Release events storage (the <c>releases</c> schema).</summary>
internal interface IReleasesRepository
{
    /// <summary>Events in a country between two dates (inclusive), optionally for one channel.</summary>
    Task<IReadOnlyList<ReleaseEventRecord>> FindAsync(string country, DateOnly from, DateOnly to, ReleaseChannel? channel, CancellationToken cancellationToken);

    /// <summary>One title's events in a country, earliest first.</summary>
    Task<IReadOnlyList<ReleaseEventRecord>> GetForItemAsync(Guid itemId, string country, CancellationToken cancellationToken);

    /// <summary>Replaces everything one source said about one title with <paramref name="events"/>, in one save.</summary>
    Task ReplaceForSourceAsync(Guid itemId, string source, IReadOnlyList<ReleaseEventRecord> events, CancellationToken cancellationToken);
}
