using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.SharedKernel;

namespace BingeRadar.Modules.Catalog.Application;

/// <summary>Operations behind the Catalog HTTP endpoints. Layer 2 uses <see cref="StubCatalogService"/>.</summary>
internal interface ICatalogService
{
    Task<PagedResult<CatalogItemSummary>> SearchItemsAsync(CatalogItemQuery query, CancellationToken cancellationToken);

    /// <returns>The item, or null when no item has that id.</returns>
    Task<CatalogItemDetails?> GetItemAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ContentKindDto>> GetKindsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<VocabularyDto>> GetVocabulariesAsync(CancellationToken cancellationToken);

    /// <returns>The vocabulary's terms, or null when the vocabulary does not exist.</returns>
    Task<IReadOnlyList<TaxonomyTermDto>?> GetTermsAsync(string vocabularyCode, CancellationToken cancellationToken);
}
