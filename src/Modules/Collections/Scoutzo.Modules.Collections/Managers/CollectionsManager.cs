using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Collections.BusinessObjects;
using Scoutzo.Modules.Collections.Contracts;
using Scoutzo.Modules.Collections.Repositories;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.SharedKernel;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Collections.Managers;

/// <summary>
/// Collections for one user. Every lookup is scoped to the user id, so another user's collection is indistinguishable
/// from one that doesn't exist (404). Every user has one default collection, the Watchlist, created on first use.
/// </summary>
internal sealed class CollectionsManager(
    ICollectionsRepository collections,
    ICatalogQueries catalog,
    IExperienceQueries experiences,
    IOptions<Limits> limits,
    TimeProvider time) : ISavedItemsQueries
{
    public const string DefaultName = "Watchlist";
    private const int PreviewCount = 4;

    public async Task<IReadOnlyList<CollectionSummary>> ListAsync(Guid userId, CancellationToken ct)
    {
        await EnsureDefaultAsync(userId, ct);
        var overviews = await collections.ListOverviewsAsync(userId, PreviewCount, ct);
        var posters = await PostersAsync(overviews.SelectMany(c => c.PreviewTitleIds), ct);
        return [.. overviews.Select(o => Summary(
            o.Collection, o.Count, [.. o.PreviewTitleIds.Select(id => posters.GetValueOrDefault(id)).OfType<string>()]))];
    }

    public async Task<Result<CollectionSummary>> CreateAsync(Guid userId, string? name, CancellationToken ct)
    {
        if (ValidateName(name) is { } error)
        {
            return Result<CollectionSummary>.Fail(Outcome.Invalid, error);
        }

        await EnsureDefaultAsync(userId, ct);
        var trimmed = name!.Trim();
        if (await collections.CountAsync(userId, ct) >= limits.Value.MaxCollections)
        {
            return Result<CollectionSummary>.Fail(Outcome.LimitReached, $"You can have up to {limits.Value.MaxCollections} collections.");
        }

        if (await collections.NameExistsAsync(userId, trimmed, exceptId: null, ct))
        {
            return Result<CollectionSummary>.Fail(Outcome.Conflict, "You already have a collection with this name.");
        }

        var created = await collections.AddAsync(userId, trimmed, time.GetUtcNow(), ct);
        return Result<CollectionSummary>.Ok(Summary(created, 0, []));
    }

    public async Task<Result<CollectionDetails>> GetAsync(Guid userId, Guid id, int page, int pageSize, CancellationToken ct)
    {
        var collection = await collections.FindAsync(userId, id, ct);
        if (collection is null)
        {
            return Result<CollectionDetails>.Fail(Outcome.NotFound, "Collection not found.");
        }

        var (total, pageItems) = await collections.GetItemsPageAsync(id, page, pageSize, ct);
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

        var collection = await collections.FindAsync(userId, id, ct);
        if (collection is null)
        {
            return Result<CollectionSummary>.Fail(Outcome.NotFound, "Collection not found.");
        }

        if (collection.IsDefault)
        {
            return Result<CollectionSummary>.Fail(Outcome.Invalid, "The Watchlist can't be renamed.");
        }

        var trimmed = name!.Trim();
        if (await collections.NameExistsAsync(userId, trimmed, exceptId: id, ct))
        {
            return Result<CollectionSummary>.Fail(Outcome.Conflict, "You already have a collection with this name.");
        }

        var renamed = await collections.RenameAsync(id, trimmed, time.GetUtcNow(), ct);
        return Result<CollectionSummary>.Ok(Summary(renamed, await collections.CountItemsAsync(id, ct), []));
    }

    public async Task<Outcome> DeleteAsync(Guid userId, Guid id, CancellationToken ct)
    {
        var collection = await collections.FindAsync(userId, id, ct);
        if (collection is null)
        {
            return Outcome.NotFound;
        }

        if (collection.IsDefault)
        {
            return Outcome.Invalid;
        }

        await collections.DeleteAsync(id, ct);
        return Outcome.Ok;
    }

    public async Task<Result<SavedItem>> AddItemAsync(Guid userId, Guid collectionId, SavedItemType? type, Guid? itemId, CancellationToken ct)
    {
        if (type is null || itemId is null || itemId == Guid.Empty)
        {
            return Result<SavedItem>.Fail(Outcome.Invalid, "itemType and itemId are required.");
        }

        if (await collections.FindAsync(userId, collectionId, ct) is null)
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

        if (await collections.ContainsAsync(collectionId, type.Value, itemId.Value, ct))
        {
            return Result<SavedItem>.Fail(Outcome.Conflict, "Already in this collection.");
        }

        if (await collections.CountItemsAsync(collectionId, ct) >= limits.Value.MaxItemsPerCollection)
        {
            return Result<SavedItem>.Fail(Outcome.LimitReached, $"A collection can hold up to {limits.Value.MaxItemsPerCollection} items.");
        }

        await collections.AddItemAsync(collectionId, type.Value, itemId.Value, now, ct);
        return Result<SavedItem>.Ok(saved);
    }

    public async Task<Outcome> RemoveItemAsync(Guid userId, Guid collectionId, SavedItemType type, Guid itemId, CancellationToken ct)
    {
        if (await collections.FindAsync(userId, collectionId, ct) is null)
        {
            return Outcome.NotFound;
        }

        return await collections.RemoveItemAsync(collectionId, type, itemId, time.GetUtcNow(), ct) ? Outcome.Ok : Outcome.NotFound;
    }

    public async Task<IReadOnlyList<CollectionMembership>> MembershipAsync(Guid userId, SavedItemType type, Guid itemId, CancellationToken ct)
    {
        await EnsureDefaultAsync(userId, ct);
        return await collections.MembershipAsync(userId, type, itemId, ct);
    }

    public Task<IReadOnlyList<Guid>> GetSavedItemIdsAsync(Guid userId, SavedItemType type, CancellationToken cancellationToken) =>
        collections.GetSavedItemIdsAsync(userId, type, cancellationToken);

    /// <summary>Creates the user's Watchlist on first use.</summary>
    private async Task EnsureDefaultAsync(Guid userId, CancellationToken ct)
    {
        if (!await collections.HasDefaultAsync(userId, ct))
        {
            await collections.AddDefaultAsync(userId, DefaultName, time.GetUtcNow(), ct);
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

    private static CollectionSummary Summary(CollectionRecord c, int count, IReadOnlyList<string> preview) =>
        new(c.Id, c.Name, c.IsDefault, count, preview, c.CreatedAt, c.UpdatedAt);
}
