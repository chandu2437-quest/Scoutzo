using BingeRadar.SharedKernel;

namespace BingeRadar.Modules.Releases.Application;

/// <summary>Operations behind the Releases endpoints.</summary>
internal interface IReleasesService
{
    Task<PagedResult<ReleaseCalendarEntry>> GetCalendarAsync(ReleaseCalendarQuery query, CancellationToken cancellationToken);

    Task<ItemReleases> GetItemReleasesAsync(Guid itemId, string country, CancellationToken cancellationToken);
}

/// <summary>
/// Used when no database is configured. Release dates must come from a data source, so instead of
/// inventing sample releases this returns empty results.
/// </summary>
internal sealed class EmptyReleasesService : IReleasesService
{
    public Task<PagedResult<ReleaseCalendarEntry>> GetCalendarAsync(ReleaseCalendarQuery query, CancellationToken cancellationToken) =>
        Task.FromResult(new PagedResult<ReleaseCalendarEntry>([], query.Page, query.PageSize, 0));

    public Task<ItemReleases> GetItemReleasesAsync(Guid itemId, string country, CancellationToken cancellationToken) =>
        Task.FromResult(new ItemReleases(itemId, country, []));
}
