using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Catalog.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BingeRadar.Modules.Catalog.Infrastructure;

/// <summary>
/// Creates or updates an item from provider data, matched by the provider's external id.
/// Only that provider's genre terms are replaced; AI and editor terms are never touched.
/// </summary>
internal sealed class CatalogImporter(CatalogDbContext db, TimeProvider time, ILogger<CatalogImporter> logger) : ICatalogImporter
{
    public async Task<CatalogImportResult> UpsertAsync(ImportedCatalogItem source, CancellationToken cancellationToken)
    {
        if (!source.ExternalIds.TryGetValue(source.Source, out var key) || string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException($"ExternalIds must contain the '{source.Source}' id that identifies the item.", nameof(source));
        }

        if (!await db.ContentKinds.AnyAsync(k => k.Code == source.Kind, cancellationToken))
        {
            throw new ArgumentException($"Unknown content kind '{source.Kind}'.", nameof(source));
        }

        var genres = await EnsureTermsAsync(Vocabulary.Genre, source.Genres, cancellationToken);
        var now = time.GetUtcNow();

        var existingId = await db.ExternalIds
            .Where(x => x.Source == source.Source && x.Value == key)
            .Select(x => (Guid?)x.ItemId)
            .FirstOrDefaultAsync(cancellationToken);

        CatalogItem item;
        if (existingId is { } id)
        {
            item = await db.Items
                .Include(i => i.Terms).ThenInclude(t => t.Term)
                .Include(i => i.ExternalIds)
                .AsSplitQuery()
                .SingleAsync(i => i.Id == id, cancellationToken);
        }
        else
        {
            item = CatalogItem.Create(now);
            db.Items.Add(item);
        }

        var attributesJson = source.Attributes is { Count: > 0 } attributes ? attributes.ToJsonString() : null;
        var changed = item.ApplyImport(source, attributesJson, now);
        changed |= item.ReplaceProviderTerms(Vocabulary.Genre, genres);
        changed |= await SyncExternalIdsAsync(item, source.ExternalIds, cancellationToken);

        if (changed)
        {
            item.MarkUpdated(now);
            await db.SaveChangesAsync(cancellationToken);
        }

        var outcome = existingId is null ? CatalogImportOutcome.Created
            : changed ? CatalogImportOutcome.Updated
            : CatalogImportOutcome.Unchanged;
        return new CatalogImportResult(item.Id, outcome);
    }

    /// <summary>Finds the vocabulary's terms by code, creating (and saving) the missing ones so they have ids.</summary>
    private async Task<IReadOnlyCollection<TaxonomyTerm>> EnsureTermsAsync(
        string vocabularyCode, IReadOnlyList<ImportedTerm> wanted, CancellationToken cancellationToken)
    {
        var distinct = wanted.DistinctBy(t => t.Code).ToList();
        var codes = distinct.Select(t => t.Code).ToList();
        var terms = await db.TaxonomyTerms
            .Where(t => t.VocabularyCode == vocabularyCode && codes.Contains(t.Code))
            .ToListAsync(cancellationToken);

        var missing = distinct
            .Where(w => terms.All(t => t.Code != w.Code))
            .Select(w => new TaxonomyTerm(vocabularyCode, w.Code, w.DisplayName))
            .ToList();

        if (missing.Count > 0)
        {
            logger.LogInformation("Creating {Vocabulary} terms: {Codes}", vocabularyCode, string.Join(", ", missing.Select(t => t.Code)));
            db.TaxonomyTerms.AddRange(missing);
            await db.SaveChangesAsync(cancellationToken);
            terms.AddRange(missing);
        }

        return terms;
    }

    /// <summary>Adds new external ids and replaces changed ones. An id already owned by another item is skipped.</summary>
    private async Task<bool> SyncExternalIdsAsync(
        CatalogItem item, IReadOnlyDictionary<string, string> externalIds, CancellationToken cancellationToken)
    {
        var changed = false;
        foreach (var (source, value) in externalIds)
        {
            var current = item.ExternalIds.FirstOrDefault(x => x.Source == source);
            if (current?.Value == value)
            {
                continue;
            }

            var ownedElsewhere = await db.ExternalIds.AnyAsync(
                x => x.Source == source && x.Value == value && x.ItemId != item.Id, cancellationToken);
            if (ownedElsewhere)
            {
                logger.LogWarning("External id {Source}:{Value} already belongs to another item; not adding it to {ItemId}",
                    source, value, item.Id);
                continue;
            }

            if (current is not null)
            {
                item.ExternalIds.Remove(current);
            }

            item.ExternalIds.Add(new ExternalId(source, value, item.Id));
            changed = true;
        }

        return changed;
    }
}

internal sealed class CatalogQueries(CatalogDbContext db) : ICatalogQueries
{
    public Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken) =>
        db.ExternalIds.AsNoTracking()
            .Where(x => x.Source == source && x.Value == value)
            .Select(x => (Guid?)x.ItemId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<IReadOnlyList<CatalogItemSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        CatalogProjections.ToSummariesAsync(db.Items.AsNoTracking().Where(i => ids.Contains(i.Id)), cancellationToken);
}
