using System.Text.Json.Nodes;
using Scoutzo.Modules.Catalog.BusinessObjects;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Catalog.DataObjects;
using Scoutzo.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Catalog.Repositories;

/// <summary>The catalog in SQL Server (EF Core): title search and details, taxonomy, lookups, and provider imports.</summary>
internal sealed class CatalogRepository(CatalogDbContext db, ILogger<CatalogRepository> logger) : ICatalogRepository
{
    public async Task<PagedResult<CatalogItemSummary>> SearchItemsAsync(CatalogItemQuery query, CancellationToken cancellationToken)
    {
        IQueryable<CatalogItem> items = db.Items.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var q = query.Q.Trim();
            items = items.Where(i => i.Title.Contains(q) || i.OriginalTitle.Contains(q));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            var kind = query.Kind.Trim().ToLowerInvariant();
            items = items.Where(i => i.KindCode == kind);
        }

        if (!string.IsNullOrWhiteSpace(query.Language))
        {
            var language = query.Language.Trim().ToLowerInvariant();
            items = items.Where(i => i.OriginalLanguage == language);
        }

        if (!string.IsNullOrWhiteSpace(query.Genre))
        {
            var genre = query.Genre.Trim().ToLowerInvariant();
            items = items.Where(i => i.Terms.Any(t => t.Term.VocabularyCode == Vocabulary.Genre && t.Term.Code == genre));
        }

        if (query.YearFrom is { } yearFrom)
        {
            items = items.Where(i => i.ReleaseYear >= yearFrom);
        }

        if (query.YearTo is { } yearTo)
        {
            items = items.Where(i => i.ReleaseYear <= yearTo);
        }

        if (query.ReleasedFrom is { } releasedFrom)
        {
            items = items.Where(i => i.ReleaseDate >= releasedFrom);
        }

        if (query.ReleasedTo is { } releasedTo)
        {
            items = items.Where(i => i.ReleaseDate <= releasedTo);
        }

        if (query.MinRating is { } minRating)
        {
            items = items.Where(i => i.VoteAverage >= minRating);
        }

        var total = await items.CountAsync(cancellationToken);

        var ordered = query.Sort switch
        {
            CatalogSort.Rating => items.OrderByDescending(i => i.VoteAverage).ThenByDescending(i => i.VoteCount),
            CatalogSort.Newest => items.OrderByDescending(i => i.ReleaseDate.HasValue).ThenByDescending(i => i.ReleaseDate),
            CatalogSort.Title => items.OrderBy(i => i.Title),
            _ => items.OrderByDescending(i => i.Popularity),
        };

        var page = ordered.ThenBy(i => i.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize);
        var summaries = await CatalogProjections.ToSummariesAsync(page, cancellationToken);
        return new PagedResult<CatalogItemSummary>(summaries, query.Page, query.PageSize, total);
    }

    public async Task<CatalogItemDetails?> GetItemAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await db.Items.AsNoTracking()
            .Include(i => i.Terms).ThenInclude(t => t.Term)
            .Include(i => i.ExternalIds)
            .AsSplitQuery()
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (item is null)
        {
            return null;
        }

        var terms = item.Terms
            .OrderBy(t => t.Term.VocabularyCode).ThenBy(t => t.Source).ThenByDescending(t => t.Confidence).ThenBy(t => t.Term.Id)
            .Select(t => new CatalogItemTerm(t.Term.VocabularyCode, t.Term.Code, t.Term.DisplayName, t.Source, t.Confidence))
            .ToList();

        return new CatalogItemDetails(
            item.Id,
            item.KindCode,
            item.Title,
            item.OriginalTitle,
            item.OriginalLanguage,
            item.ReleaseYear,
            item.PosterPath,
            item.VoteAverage,
            [.. terms.Where(t => t.Vocabulary == Vocabulary.Genre).Select(t => t.Code).Distinct()],
            item.Overview,
            item.ReleaseDate,
            item.RuntimeMinutes,
            item.BackdropPath,
            item.VoteCount,
            item.ExternalIds.ToDictionary(x => x.Source, x => x.Value),
            terms,
            item.AttributesJson is null ? null : JsonNode.Parse(item.AttributesJson) as JsonObject);
    }

    public async Task<IReadOnlyList<ContentKindItem>> GetKindsAsync(CancellationToken cancellationToken) =>
        await db.ContentKinds.AsNoTracking()
            .OrderBy(k => k.Code)
            .Select(k => new ContentKindItem(k.Code, k.DisplayName))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<VocabularyItem>> GetVocabulariesAsync(CancellationToken cancellationToken) =>
        await db.Vocabularies.AsNoTracking()
            .OrderBy(v => v.Code)
            .Select(v => new VocabularyItem(v.Code, v.DisplayName, v.Description))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TaxonomyTermItem>?> GetTermsAsync(string vocabularyCode, CancellationToken cancellationToken)
    {
        var code = vocabularyCode.Trim().ToLowerInvariant();
        if (!await db.Vocabularies.AnyAsync(v => v.Code == code, cancellationToken))
        {
            return null;
        }

        return await db.TaxonomyTerms.AsNoTracking()
            .Where(t => t.VocabularyCode == code)
            .OrderBy(t => t.DisplayName)
            .Select(t => new TaxonomyTermItem(t.Code, t.DisplayName))
            .ToListAsync(cancellationToken);
    }

    public Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken) =>
        db.ExternalIds.AsNoTracking()
            .Where(x => x.Source == source && x.Value == value)
            .Select(x => (Guid?)x.ItemId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<string?> GetExternalIdAsync(Guid itemId, string source, CancellationToken cancellationToken) =>
        db.ExternalIds.AsNoTracking()
            .Where(x => x.ItemId == itemId && x.Source == source)
            .Select(x => x.Value)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<IReadOnlyList<CatalogItemSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        CatalogProjections.ToSummariesAsync(db.Items.AsNoTracking().Where(i => ids.Contains(i.Id)), cancellationToken);

    /// <summary>
    /// Creates or updates an item from provider data, matched by the provider's external id (<paramref name="key"/>).
    /// Only that provider's genre terms are replaced; AI and editor terms are never touched.
    /// </summary>
    public async Task<CatalogImportResult> UpsertFromProviderAsync(ImportedCatalogItem source, string key, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (!await db.ContentKinds.AnyAsync(k => k.Code == source.Kind, cancellationToken))
        {
            throw new ArgumentException($"Unknown content kind '{source.Kind}'.", nameof(source));
        }

        var genres = await EnsureTermsAsync(Vocabulary.Genre, source.Genres, cancellationToken);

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

internal static class CatalogProjections
{
    /// <summary>Runs the query and maps rows to summaries, keeping the query's order.</summary>
    public static async Task<IReadOnlyList<CatalogItemSummary>> ToSummariesAsync(
        IQueryable<CatalogItem> items, CancellationToken cancellationToken)
    {
        var rows = await items
            .Select(i => new
            {
                i.Id,
                i.KindCode,
                i.Title,
                i.OriginalTitle,
                i.OriginalLanguage,
                i.ReleaseYear,
                i.PosterPath,
                i.VoteAverage,
                i.RuntimeMinutes,
                Genres = i.Terms
                    .Where(t => t.Term.VocabularyCode == Vocabulary.Genre)
                    .OrderBy(t => t.Term.Id)
                    .Select(t => t.Term.Code)
                    .ToList(),
            })
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.Select(r => new CatalogItemSummary(
                r.Id, r.KindCode, r.Title, r.OriginalTitle, r.OriginalLanguage, r.ReleaseYear, r.PosterPath, r.VoteAverage,
                [.. r.Genres.Distinct()], r.RuntimeMinutes)),
        ];
    }
}
