using Scoutzo.Modules.Collections.BusinessObjects;
using Scoutzo.Modules.Collections.Contracts;
using Scoutzo.Modules.Collections.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Collections.Repositories;

/// <summary>Collections in SQL Server (EF Core).</summary>
internal sealed class CollectionsRepository(CollectionsDbContext db) : ICollectionsRepository
{
    public Task<bool> HasDefaultAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Collections.AnyAsync(c => c.UserId == userId && c.IsDefault, cancellationToken);

    public async Task AddDefaultAsync(Guid userId, string name, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var collection = new Collection(userId, name, isDefault: true, now);
        db.Collections.Add(collection);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Another request created it first (unique filtered index on the default collection).
            db.Entry(collection).State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyList<CollectionOverview>> ListOverviewsAsync(Guid userId, int previewCount, CancellationToken cancellationToken)
    {
        var rows = await db.Collections.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Name)
            .Select(c => new
            {
                c.Id, c.UserId, c.Name, c.IsDefault, c.CreatedAt, c.UpdatedAt,
                Count = c.Items.Count,
                Preview = c.Items.Where(i => i.ItemType == SavedItemType.Title).OrderByDescending(i => i.AddedAt).Select(i => i.ItemId).Take(previewCount).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return [.. rows.Select(c => new CollectionOverview(
            new CollectionRecord(c.Id, c.UserId, c.Name, c.IsDefault, c.CreatedAt, c.UpdatedAt), c.Count, c.Preview))];
    }

    public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken) =>
        db.Collections.CountAsync(c => c.UserId == userId, cancellationToken);

    public Task<bool> NameExistsAsync(Guid userId, string name, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Collections.AnyAsync(c => c.UserId == userId && c.Name == name && (exceptId == null || c.Id != exceptId), cancellationToken);

    public async Task<CollectionRecord> AddAsync(Guid userId, string name, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var collection = new Collection(userId, name, isDefault: false, now);
        db.Collections.Add(collection);
        await db.SaveChangesAsync(cancellationToken);
        return ToRecord(collection);
    }

    public async Task<CollectionRecord?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken) =>
        await db.Collections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken) is { } c
            ? ToRecord(c)
            : null;

    public async Task<(int Total, IReadOnlyList<SavedItemRecord> Items)> GetItemsPageAsync(
        Guid collectionId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var items = db.Items.AsNoTracking().Where(i => i.CollectionId == collectionId);
        var total = await items.CountAsync(cancellationToken);
        var pageItems = await items.OrderByDescending(i => i.AddedAt).ThenBy(i => i.ItemId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (total, [.. pageItems.Select(i => new SavedItemRecord(i.ItemType, i.ItemId, i.AddedAt))]);
    }

    public async Task<CollectionRecord> RenameAsync(Guid id, string name, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var collection = await db.Collections.FirstAsync(c => c.Id == id, cancellationToken);
        collection.Rename(name, now);
        await db.SaveChangesAsync(cancellationToken);
        return ToRecord(collection);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var collection = await db.Collections.FirstAsync(c => c.Id == id, cancellationToken);
        db.Collections.Remove(collection); // items go with it (cascade)
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountItemsAsync(Guid collectionId, CancellationToken cancellationToken) =>
        db.Items.CountAsync(i => i.CollectionId == collectionId, cancellationToken);

    public Task<bool> ContainsAsync(Guid collectionId, SavedItemType type, Guid itemId, CancellationToken cancellationToken) =>
        db.Items.AnyAsync(i => i.CollectionId == collectionId && i.ItemType == type && i.ItemId == itemId, cancellationToken);

    public async Task AddItemAsync(Guid collectionId, SavedItemType type, Guid itemId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var collection = await db.Collections.FirstAsync(c => c.Id == collectionId, cancellationToken);
        db.Items.Add(new CollectionItem(collectionId, type, itemId, now));
        collection.Touch(now);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RemoveItemAsync(Guid collectionId, SavedItemType type, Guid itemId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var item = await db.Items.FirstOrDefaultAsync(i => i.CollectionId == collectionId && i.ItemType == type && i.ItemId == itemId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        var collection = await db.Collections.FirstAsync(c => c.Id == collectionId, cancellationToken);
        db.Items.Remove(item);
        collection.Touch(now);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<CollectionMembership>> MembershipAsync(Guid userId, SavedItemType type, Guid itemId, CancellationToken cancellationToken) =>
        await db.Collections.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Name)
            .Select(c => new CollectionMembership(c.Id, c.Name, c.IsDefault, c.Items.Any(i => i.ItemType == type && i.ItemId == itemId)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetSavedItemIdsAsync(Guid userId, SavedItemType type, CancellationToken cancellationToken) =>
        await db.Items.AsNoTracking()
            .Where(i => i.ItemType == type && db.Collections.Any(c => c.Id == i.CollectionId && c.UserId == userId))
            .Select(i => i.ItemId)
            .Distinct()
            .ToListAsync(cancellationToken);

    private static CollectionRecord ToRecord(Collection c) => new(c.Id, c.UserId, c.Name, c.IsDefault, c.CreatedAt, c.UpdatedAt);
}
