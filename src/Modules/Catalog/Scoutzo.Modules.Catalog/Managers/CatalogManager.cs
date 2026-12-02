using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Catalog.BusinessObjects;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Catalog.Repositories;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Catalog.Managers;

/// <summary>
/// The catalog for the HTTP endpoints and for other modules: lookups (<see cref="ICatalogQueries"/>) and provider imports
/// (<see cref="ICatalogImporter"/>). An import must name the provider id that identifies the title.
/// </summary>
internal sealed class CatalogManager(ICatalogRepository catalog, TimeProvider time, IDurableCache durable) : ICatalogQueries, ICatalogImporter
{
    /// <summary>
    /// Lists (browse pages, popular rows) and the small reference lists are the same for everyone and change only with
    /// an import, so where a durable cache is configured they are answered from it: a cold start doesn't wake the
    /// database for them, and a new import shows within this time.
    /// </summary>
    private static readonly TimeSpan ListsValidFor = TimeSpan.FromHours(6);
    private static readonly TimeSpan ReferenceValidFor = TimeSpan.FromHours(24);

    public Task<PagedResult<CatalogItemSummary>> SearchItemsAsync(CatalogItemQuery query, CancellationToken cancellationToken) =>
        durable.GetOrCreateAsync($"catalog-items|{query}", ListsValidFor, ct => catalog.SearchItemsAsync(query, ct), cancellationToken);

    /// <summary>A title's details: kept like the lists (title pages and the Movies page's featured titles ask for them).</summary>
    public Task<CatalogItemDetails?> GetItemAsync(Guid id, CancellationToken cancellationToken) =>
        durable.GetOrCreateFoundAsync($"catalog-item|{id:N}", ListsValidFor, ct => catalog.GetItemAsync(id, ct), cancellationToken);

    public Task<IReadOnlyList<ContentKindItem>> GetKindsAsync(CancellationToken cancellationToken) =>
        durable.GetOrCreateAsync("catalog-kinds", ReferenceValidFor, catalog.GetKindsAsync, cancellationToken);

    public Task<IReadOnlyList<VocabularyItem>> GetVocabulariesAsync(CancellationToken cancellationToken) =>
        durable.GetOrCreateAsync("catalog-vocabularies", ReferenceValidFor, catalog.GetVocabulariesAsync, cancellationToken);

    public Task<IReadOnlyList<TaxonomyTermItem>?> GetTermsAsync(string vocabularyCode, CancellationToken cancellationToken) =>
        durable.GetOrCreateAsync($"catalog-terms|{vocabularyCode}", ReferenceValidFor, ct => catalog.GetTermsAsync(vocabularyCode, ct), cancellationToken);

    public Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken) =>
        catalog.FindIdByExternalIdAsync(source, value, cancellationToken);

    public Task<string?> GetExternalIdAsync(Guid itemId, string source, CancellationToken cancellationToken) =>
        catalog.GetExternalIdAsync(itemId, source, cancellationToken);

    public Task<IReadOnlyList<CatalogItemSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        catalog.GetSummariesAsync(ids, cancellationToken);

    public async Task<IReadOnlyList<CatalogItemSummary>> GetPopularAsync(PopularTitlesQuery query, CancellationToken cancellationToken) =>
        (await SearchItemsAsync(new CatalogItemQuery(null, query.Kind, query.Language, query.Genre, null, null, null, null,
            query.MinRating, CatalogSort.Popularity, 1, Math.Clamp(query.Take, 1, 50)), cancellationToken)).Items;

    public Task<CatalogImportResult> UpsertAsync(ImportedCatalogItem source, CancellationToken cancellationToken)
    {
        if (!source.ExternalIds.TryGetValue(source.Source, out var key) || string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException($"ExternalIds must contain the '{source.Source}' id that identifies the item.", nameof(source));
        }

        return catalog.UpsertFromProviderAsync(source, key, time.GetUtcNow(), cancellationToken);
    }
}
