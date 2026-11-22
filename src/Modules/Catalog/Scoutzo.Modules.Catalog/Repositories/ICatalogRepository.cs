using Scoutzo.Modules.Catalog.BusinessObjects;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Catalog.Repositories;

/// <summary>Titles, taxonomy and external ids (the <c>catalog</c> schema), or in-memory sample titles without a database.</summary>
internal interface ICatalogRepository
{
    Task<PagedResult<CatalogItemSummary>> SearchItemsAsync(CatalogItemQuery query, CancellationToken cancellationToken);

    /// <returns>The item, or null when no item has that id.</returns>
    Task<CatalogItemDetails?> GetItemAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContentKindItem>> GetKindsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<VocabularyItem>> GetVocabulariesAsync(CancellationToken cancellationToken);

    /// <returns>The vocabulary's terms, or null when the vocabulary does not exist.</returns>
    Task<IReadOnlyList<TaxonomyTermItem>?> GetTermsAsync(string vocabularyCode, CancellationToken cancellationToken);

    /// <returns>Summaries of the known items among <paramref name="ids"/>, in no particular order.</returns>
    Task<IReadOnlyList<CatalogItemSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken);

    Task<string?> GetExternalIdAsync(Guid itemId, string source, CancellationToken cancellationToken);

    /// <summary>Creates or updates the item the provider identifies by <paramref name="externalKey"/>.</summary>
    Task<CatalogImportResult> UpsertFromProviderAsync(ImportedCatalogItem item, string externalKey, DateTimeOffset now, CancellationToken cancellationToken);
}
