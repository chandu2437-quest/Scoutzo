using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Users.Repositories;

/// <summary>Remembered searches in SQL Server (EF Core).</summary>
internal sealed class SearchHistoryRepository(UsersDbContext db) : ISearchHistoryRepository
{
    public async Task AddAsync(Guid userId, string kind, string value, string? label, DateTimeOffset now, int keep, CancellationToken cancellationToken)
    {
        await db.SearchHistory.Where(s => s.UserId == userId && s.Kind == kind && s.Value == value).ExecuteDeleteAsync(cancellationToken);
        db.SearchHistory.Add(new SearchHistoryEntry(Guid.CreateVersion7(now), userId, kind, value, label, now));
        await db.SaveChangesAsync(cancellationToken);

        var beyond = await db.SearchHistory.Where(s => s.UserId == userId)
            .OrderByDescending(s => s.SearchedAt).ThenByDescending(s => s.Id)
            .Skip(keep).Select(s => s.Id)
            .ToListAsync(cancellationToken);
        if (beyond.Count > 0)
        {
            await db.SearchHistory.Where(s => beyond.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<RecentSearchItem>> ListAsync(Guid userId, int limit, CancellationToken cancellationToken) =>
        await db.SearchHistory.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.SearchedAt).ThenByDescending(s => s.Id)
            .Take(limit)
            .Select(s => new RecentSearchItem(s.Id, s.Kind, s.Value, s.Label, s.SearchedAt))
            .ToListAsync(cancellationToken);

    public async Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await db.SearchHistory.Where(s => s.UserId == userId && s.Id == id).ExecuteDeleteAsync(cancellationToken) > 0;

    public Task ClearAsync(Guid userId, CancellationToken cancellationToken) =>
        db.SearchHistory.Where(s => s.UserId == userId).ExecuteDeleteAsync(cancellationToken);
}

/// <summary>Without a database nobody is signed in, so nothing is remembered.</summary>
internal sealed class EmptySearchHistoryRepository : ISearchHistoryRepository
{
    public Task AddAsync(Guid userId, string kind, string value, string? label, DateTimeOffset now, int keep, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<RecentSearchItem>> ListAsync(Guid userId, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RecentSearchItem>>([]);

    public Task<bool> DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken) => Task.FromResult(false);

    public Task ClearAsync(Guid userId, CancellationToken cancellationToken) => Task.CompletedTask;
}
