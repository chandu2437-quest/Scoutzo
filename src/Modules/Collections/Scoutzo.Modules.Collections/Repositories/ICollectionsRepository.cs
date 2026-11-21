using Scoutzo.Modules.Collections.BusinessObjects;
using Scoutzo.Modules.Collections.Contracts;

namespace Scoutzo.Modules.Collections.Repositories;

/// <summary>Collections and their saved items (the <c>collections</c> schema). Every read is scoped to one user.</summary>
internal interface ICollectionsRepository
{
    Task<bool> HasDefaultAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Adds the default collection. A concurrent duplicate (unique index) is ignored.</summary>
    Task AddDefaultAsync(Guid userId, string name, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The user's collections, the default first then by name, with counts and up to <paramref name="previewCount"/> newest title ids.</summary>
    Task<IReadOnlyList<CollectionOverview>> ListOverviewsAsync(Guid userId, int previewCount, CancellationToken cancellationToken);

    Task<int> CountAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> NameExistsAsync(Guid userId, string name, Guid? exceptId, CancellationToken cancellationToken);

    Task<CollectionRecord> AddAsync(Guid userId, string name, DateTimeOffset now, CancellationToken cancellationToken);

    /// <returns>Null when it doesn't exist or belongs to someone else.</returns>
    Task<CollectionRecord?> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken);

    /// <summary>One page of a collection's items, newest first, and the total count.</summary>
    Task<(int Total, IReadOnlyList<SavedItemRecord> Items)> GetItemsPageAsync(Guid collectionId, int page, int pageSize, CancellationToken cancellationToken);

    Task<CollectionRecord> RenameAsync(Guid id, string name, DateTimeOffset now, CancellationToken cancellationToken);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<int> CountItemsAsync(Guid collectionId, CancellationToken cancellationToken);

    Task<bool> ContainsAsync(Guid collectionId, SavedItemType type, Guid itemId, CancellationToken cancellationToken);

    /// <summary>Adds an item and marks the collection as updated, in one save.</summary>
    Task AddItemAsync(Guid collectionId, SavedItemType type, Guid itemId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Removes an item and marks the collection as updated. False if it wasn't there.</summary>
    Task<bool> RemoveItemAsync(Guid collectionId, SavedItemType type, Guid itemId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Each of the user's collections (default first, then by name) and whether it holds the item.</summary>
    Task<IReadOnlyList<CollectionMembership>> MembershipAsync(Guid userId, SavedItemType type, Guid itemId, CancellationToken cancellationToken);

    /// <summary>Distinct ids of everything of one type the user saved, in any collection.</summary>
    Task<IReadOnlyList<Guid>> GetSavedItemIdsAsync(Guid userId, SavedItemType type, CancellationToken cancellationToken);
}
