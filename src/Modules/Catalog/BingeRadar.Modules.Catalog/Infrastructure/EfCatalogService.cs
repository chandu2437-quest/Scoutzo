using System.Text.Json.Nodes;
using BingeRadar.Modules.Catalog.Application;
using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Catalog.Domain;
using BingeRadar.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace BingeRadar.Modules.Catalog.Infrastructure;

/// <summary>Database-backed implementation of the Catalog endpoints (replaces <see cref="StubCatalogService"/>).</summary>
internal sealed class EfCatalogService(CatalogDbContext db) : ICatalogService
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

    public async Task<IReadOnlyList<ContentKindDto>> GetKindsAsync(CancellationToken cancellationToken) =>
        await db.ContentKinds.AsNoTracking()
            .OrderBy(k => k.Code)
            .Select(k => new ContentKindDto(k.Code, k.DisplayName))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<VocabularyDto>> GetVocabulariesAsync(CancellationToken cancellationToken) =>
        await db.Vocabularies.AsNoTracking()
            .OrderBy(v => v.Code)
            .Select(v => new VocabularyDto(v.Code, v.DisplayName, v.Description))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<TaxonomyTermDto>?> GetTermsAsync(string vocabularyCode, CancellationToken cancellationToken)
    {
        var code = vocabularyCode.Trim().ToLowerInvariant();
        if (!await db.Vocabularies.AnyAsync(v => v.Code == code, cancellationToken))
        {
            return null;
        }

        return await db.TaxonomyTerms.AsNoTracking()
            .Where(t => t.VocabularyCode == code)
            .OrderBy(t => t.DisplayName)
            .Select(t => new TaxonomyTermDto(t.Code, t.DisplayName))
            .ToListAsync(cancellationToken);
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
                [.. r.Genres.Distinct()])),
        ];
    }
}
