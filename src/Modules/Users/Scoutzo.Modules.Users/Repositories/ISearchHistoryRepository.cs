using Scoutzo.Modules.Users.BusinessObjects;

namespace Scoutzo.Modules.Users.Repositories;

/// <summary>Remembered searches (<c>users.SearchHistory</c>).</summary>
internal interface ISearchHistoryRepository
{
    /// <summary>Adds a search as the newest, removing an older entry with the same kind and value and anything beyond <paramref name="keep"/>.</summary>
    Task AddAsync(Guid userId, string kind, string value, string? label, DateTimeOffset now, int keep, CancellationToken cancellationToken);

    /// <summary>Newest first.</summary>
    Task<IReadOnlyList<RecentSearchItem>> ListAsync(Guid userId, int limit, CancellationToken cancellationToken);

    /// <returns>False when there's no such entry for this user.</returns>
    Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    Task ClearAsync(Guid userId, CancellationToken cancellationToken);
}
