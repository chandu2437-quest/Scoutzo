using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Collections.Contracts;
using BingeRadar.Modules.Collections.Domain;
using BingeRadar.Modules.Collections.Infrastructure;
using BingeRadar.Modules.Experiences.Contracts;
using BingeRadar.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BingeRadar.Modules.Collections.Application;

/// <summary>
/// Collections for one user. Every query is filtered by the user id, so another user's collection
/// is indistinguishable from one that doesn't exist (404).
/// </summary>
internal sealed class CollectionsService(
    CollectionsDbContext db,
    ICatalogQueries catalog,
    IExperienceQueries experiences,
    IOptions<Limits> limits,
    TimeProvider time) : ISavedItemsQueries
{
    private const int PreviewCount = 4;

    public async Task<IReadOnlyList<CollectionSummary>> ListAsync(Guid userId, CancellationToken ct)
    {
        await EnsureDefaultAsync(userId, ct);
        var collections = await db.Collections.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Name)
            .Select(c => new
            {
                c.Id, c.Name, c.IsDefault, c.CreatedAt, c.UpdatedAt,
                Count = c.Items.Count,
                Preview = c.Items.Where(i => i.ItemType == SavedItemType.Title).OrderByDescending(i => i.AddedAt).Select(i => i.ItemId).Take(PreviewCount).ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(ct);

        var posters = await PostersAsync(collections.SelectMany(c => c.Preview), ct);
        return [.. collections.Select(c => new CollectionSummary(
            c.Id, c.Name, c.IsDefault, c.Count,
            [.. c.Preview.Select(id => posters.GetValueOrDefault(id)).OfType<string>()],
            c.CreatedAt, c.UpdatedAt))];
    }

    public async Task<Result<CollectionSummary>> CreateAsync(Guid userId, string? name, CancellationToken ct)
    {
        if (ValidateName(name) is { } error)
        {
            return Result<CollectionSummary>.Fail(Outcome.Invalid, error);
        }

        await EnsureDefaultAsync(userId, ct);
        var trimmed = name!.Trim();
        if (await db.Collections.CountAsync(c => c.UserId == userId, ct) >= limits.Value.MaxCollections)
        {
            return Result<CollectionSummary>.Fail(Outcome.LimitReached, $"You can have up to {limits.Value.MaxCollections} collections.");
        }

        if (await db.Collections.AnyAsync(c => c.UserId == userId && c.Name == trimmed, ct))
        {
            return Result<CollectionSummary>.Fail(Outcome.Conflict, "You already have a collection with this name.");
        }

        var collection = new Collection(userId, trimmed, isDefault: false, time.GetUtcNow());
        db.Collections.Add(collection);
        await db.SaveChangesAsync(ct);
        return Result<CollectionSummary>.Ok(Summary(collection, 0, []));
    }

    public async Task<Result<CollectionDetails>> GetAsync(Guid userId, Guid id, int page, int pageSize, CancellationToken ct)
    {
        var collection = await db.Collections.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (collection is null)
        {
            return Result<CollectionDetails>.Fail(Outcome.NotFound, "Collection not found.");
        }

        var items = db.Items.AsNoTracking().Where(i => i.CollectionId == id);
        var total = await items.CountAsync(ct);
        var pageItems = await items.OrderByDescending(i => i.AddedAt).ThenBy(i => i.ItemId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var titles = (await catalog.GetSummariesAsync(
                [.. pageItems.Where(i => i.ItemType == SavedItemType.Title).Select(i => i.ItemId)], ct))
            .ToDictionary(t => t.Id);
        var ideas = (await experiences.GetSummariesAsync(
                [.. pageItems.Where(i => i.ItemType == SavedItemType.Experience).Select(i => i.ItemId)], ct))
            .ToDictionary(e => e.Id);
        var saved = pageItems.Select(i => i.ItemType switch
            {
                SavedItemType.Title when titles.TryGetValue(i.ItemId, out var t) => FromTitle(i.AddedAt, t),
                SavedItemType.Experience when ideas.TryGetValue(i.ItemId, out var e) => FromExperience(i.AddedAt, e),
                _ => new SavedItem(i.ItemType, i.ItemId, i.AddedAt, false, null, null, null, null, null, null, null),
            })
            .ToList();

        var preview = saved.Where(s => s.PosterPath is not null).Take(PreviewCount).Select(s => s.PosterPath!).ToList();
        return Result<CollectionDetails>.Ok(new CollectionDetails(
            Summary(collection, total, preview),
            new PagedResult<SavedItem>(saved, page, pageSize, total)));
    }

    public async Task<Result<CollectionSummary>> RenameAsync(Guid userId, Guid id, string? name, CancellationToken ct)
    {
        if (ValidateName(name) is { } error)
        {
            return Result<CollectionSummary>.Fail(Outcome.Invalid, error);
        }

        var collection = await db.Collections.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (collection is null)
        {
            return Result<CollectionSummary>.Fail(Outcome.NotFound, "Collection not found.");
        }

        if (collection.IsDefault)
        {
            return Result<CollectionSummary>.Fail(Outcome.Invalid, "The Watchlist can't be renamed.");
        }

        var trimmed = name!.Trim();
        if (await db.Collections.AnyAsync(c => c.UserId == userId && c.Name == trimmed && c.Id != id, ct))
        {
            return Result<CollectionSummary>.Fail(Outcome.Conflict, "You already have a collection with this name.");
        }

        collection.Rename(trimmed, time.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Result<CollectionSummary>.Ok(Summary(collection, await db.Items.CountAsync(i => i.CollectionId == id, ct), []));
    }

    public async Task<Outcome> DeleteAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var collection = await db.Collections.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, ct);
        if (collection is null)
        {
            return Outcome.NotFound;
        }

        if (collection.IsDefault)
        {
            return Outcome.Invalid;
        }

        db.Collections.Remove(collection);
        await db.SaveChangesAsync(ct);
        return Outcome.Ok;
    }

    public async Task<Result<SavedItem>> AddItemAsync(Guid userId, Guid collectionId, SavedItemType? type, Guid? itemId, CancellationToken ct)
    {
        if (type is null || itemId is null || itemId == Guid.Empty)
        {
            return Result<SavedItem>.Fail(Outcome.Invalid, "itemType and itemId are required.");
        }

        var collection = await db.Collections.FirstOrDefaultAsync(c => c.Id == collectionId && c.UserId == userId, ct);
        if (collection is null)
        {
            return Result<SavedItem>.Fail(Outcome.NotFound, "Collection not found.");
        }

        var now = time.GetUtcNow();
        SavedItem? saved = type switch
        {
            SavedItemType.Title => (await catalog.GetSummariesAsync([itemId.Value], ct)).FirstOrDefault() is { } t ? FromTitle(now, t) : null,
            SavedItemType.Experience => (await experiences.GetSummariesAsync([itemId.Value], ct)).FirstOrDefault() is { } e ? FromExperience(now, e) : null,
            _ => null,
        };
        if (saved is null)
        {
            return Result<SavedItem>.Fail(Outcome.Invalid, type == SavedItemType.Title ? "That title doesn't exist." : "That experience doesn't exist.");
        }

        if (await db.Items.AnyAsync(i => i.CollectionId == collectionId && i.ItemType == type && i.ItemId == itemId, ct))
        {
            return Result<SavedItem>.Fail(Outcome.Conflict, "Already in this collection.");
        }

        if (await db.Items.CountAsync(i => i.CollectionId == collectionId, ct) >= limits.Value.MaxItemsPerCollection)
        {
            return Result<SavedItem>.Fail(Outcome.LimitReached, $"A collection can hold up to {limits.Value.MaxItemsPerCollection} items.");
        }

        db.Items.Add(new CollectionItem(collectionId, type.Value, itemId.Value, now));
        collection.Touch(now);
        await db.SaveChangesAsync(ct);
        return Result<SavedItem>.Ok(saved);
    }

    public async Task<Outcome> RemoveItemAsync(Guid userId, Guid collectionId, SavedItemType type, Guid itemId, CancellationToken ct)
    {
        var collection = await db.Collections.FirstOrDefaultAsync(c => c.Id == collectionId && c.UserId == userId, ct);
        var item = collection is null
            ? null
            : await db.Items.FirstOrDefaultAsync(i => i.CollectionId == collectionId && i.ItemType == type && i.ItemId == itemId, ct);
        if (item is null)
        {
            return Outcome.NotFound;
        }

        db.Items.Remove(item);
        collection!.Touch(time.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Outcome.Ok;
    }

    public async Task<IReadOnlyList<CollectionMembership>> MembershipAsync(Guid userId, SavedItemType type, Guid itemId, CancellationToken ct)
    {
        await EnsureDefaultAsync(userId, ct);
        return await db.Collections.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.IsDefault).ThenBy(c => c.Name)
            .Select(c => new CollectionMembership(c.Id, c.Name, c.IsDefault, c.Items.Any(i => i.ItemType == type && i.ItemId == itemId)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetSavedItemIdsAsync(Guid userId, SavedItemType type, CancellationToken cancellationToken) =>
        await db.Items.AsNoTracking()
            .Where(i => i.ItemType == type && db.Collections.Any(c => c.Id == i.CollectionId && c.UserId == userId))
            .Select(i => i.ItemId)
            .Distinct()
            .ToListAsync(cancellationToken);

    /// <summary>Creates the user's Watchlist on first use. A unique index makes a concurrent duplicate fail harmlessly.</summary>
    private async Task EnsureDefaultAsync(Guid userId, CancellationToken ct)
    {
        if (await db.Collections.AnyAsync(c => c.UserId == userId && c.IsDefault, ct))
        {
            return;
        }

        var watchlist = new Collection(userId, Collection.DefaultName, isDefault: true, time.GetUtcNow());
        db.Collections.Add(watchlist);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.Entry(watchlist).State = EntityState.Detached;
        }
    }

    private async Task<Dictionary<Guid, string>> PostersAsync(IEnumerable<Guid> titleIds, CancellationToken ct)
    {
        var ids = titleIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return (await catalog.GetSummariesAsync(ids, ct))
            .Where(t => t.PosterPath is not null)
            .ToDictionary(t => t.Id, t => t.PosterPath!);
    }

    private static SavedItem FromTitle(DateTimeOffset addedAt, CatalogItemSummary t) =>
        new(SavedItemType.Title, t.Id, addedAt, true, t.Title, t.Kind, t.PosterPath, t.ReleaseYear, t.OriginalLanguage, t.VoteAverage, null);

    private static SavedItem FromExperience(DateTimeOffset addedAt, ExperienceSummary e) =>
        new(SavedItemType.Experience, e.Id, addedAt, true, e.Title, "experience", null, null, null, null, e.Summary);

    private static string? ValidateName(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "Give the collection a name."
        : name.Trim().Length > Limits.MaxNameLength ? $"Names can be at most {Limits.MaxNameLength} characters."
        : null;

    private static CollectionSummary Summary(Collection c, int count, IReadOnlyList<string> preview) =>
        new(c.Id, c.Name, c.IsDefault, count, preview, c.CreatedAt, c.UpdatedAt);
}
