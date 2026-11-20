using BingeRadar.Modules.Collections.Contracts;

namespace BingeRadar.Modules.Collections.Domain;

/// <summary>A user's named list of saved items. Every user has one default collection, the Watchlist.</summary>
internal sealed class Collection
{
    public const string DefaultName = "Watchlist";

    private Collection()
    {
    }

    public Collection(Guid userId, string name, bool isDefault, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        UserId = userId;
        Name = name;
        IsDefault = isDefault;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Name { get; private set; } = "";
    public bool IsDefault { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public List<CollectionItem> Items { get; } = [];

    public void Rename(string name, DateTimeOffset now)
    {
        Name = name;
        UpdatedAt = now;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;
}

/// <summary>One saved item in a collection. Unique per (collection, type, item).</summary>
internal sealed class CollectionItem
{
    private CollectionItem()
    {
    }

    public CollectionItem(Guid collectionId, SavedItemType itemType, Guid itemId, DateTimeOffset addedAt)
    {
        CollectionId = collectionId;
        ItemType = itemType;
        ItemId = itemId;
        AddedAt = addedAt;
    }

    public Guid CollectionId { get; private set; }
    public SavedItemType ItemType { get; private set; }

    /// <summary>The catalog item id (or experience id). Owned by another module: no foreign key.</summary>
    public Guid ItemId { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }
}
