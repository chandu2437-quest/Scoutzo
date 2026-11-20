namespace BingeRadar.Modules.Collections.Contracts;

/// <summary>What a saved item points at. Titles live in the Catalog; experiences arrive with the Experiences module.</summary>
public enum SavedItemType
{
    Title,
    Experience,
}

/// <summary>Read side for other modules, e.g. recommendations that use what a user has saved (with their consent).</summary>
public interface ISavedItemsQueries
{
    /// <returns>Ids of the user's saved items of one type, across all their collections.</returns>
    Task<IReadOnlyList<Guid>> GetSavedItemIdsAsync(Guid userId, SavedItemType type, CancellationToken cancellationToken);
}
