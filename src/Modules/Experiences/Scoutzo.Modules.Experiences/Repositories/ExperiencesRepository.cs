using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.DataObjects;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>
/// The experience queries, written once over <see cref="IExperienceSource"/> so they run the same against SQL Server
/// (translated by EF Core) and against the in-memory seed ideas.
/// </summary>
internal sealed class ExperiencesRepository(IExperienceSource source) : IExperiencesRepository
{
    public async Task<(int Total, IReadOnlyList<ExperienceRecord> Items)> SearchAsync(
        ExperienceQuery filter, bool anyOccasion, int skip, int take, CancellationToken cancellationToken)
    {
        var items = Filter(source.Published(), filter, anyOccasion);
        var total = await items.CountSafeAsync(cancellationToken);
        var page = await items.OrderBy(e => e.EditorialRank).ThenBy(e => e.Title).Skip(skip).Take(take).ToListSafeAsync(cancellationToken);
        return (total, [.. page.Select(ToRecord)]);
    }

    public async Task<IReadOnlyList<ExperienceRecord>> TopAsync(ExperienceQuery filter, bool anyOccasion, int take, CancellationToken cancellationToken) =>
        [.. (await Filter(source.Published(), filter, anyOccasion)
            .OrderBy(e => e.EditorialRank).ThenBy(e => e.Title)
            .Take(take)
            .ToListSafeAsync(cancellationToken)).Select(ToRecord)];

    public async Task<IReadOnlyList<ExperienceRecord>> GetManyAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var list = ids.Distinct().ToList();
        return [.. (await source.Published().Where(e => list.Contains(e.Id)).ToListSafeAsync(cancellationToken)).Select(ToRecord)];
    }

    private static IQueryable<Experience> Filter(IQueryable<Experience> items, ExperienceQuery query, bool anyOccasion)
    {
        // Codes are lowercase and countries uppercase in storage. Normalising here keeps the same answers whether the query runs
        // in SQL Server (case-insensitive collation) or in memory (the cached and seed sources compare exactly).
        query = query with
        {
            Occasion = query.Occasion?.Trim().ToLowerInvariant(),
            Category = query.Category?.Trim().ToLowerInvariant(),
            GoodFor = query.GoodFor?.Trim().ToLowerInvariant(),
            Country = query.Country?.Trim().ToUpperInvariant(),
        };

        if (query.Occasion is { } occasion && !anyOccasion)
        {
            items = items.Where(e => e.Tags.Any(t => t.Vocabulary == TagVocabularies.Occasion && t.Code == occasion));
        }

        if (query.Category is { } category)
        {
            items = items.Where(e => e.Tags.Any(t => t.Vocabulary == TagVocabularies.Category && t.Code == category));
        }

        if (query.GoodFor is { } goodFor)
        {
            items = items.Where(e => e.Tags.Any(t => t.Vocabulary == TagVocabularies.GoodFor && t.Code == goodFor));
        }

        if (query.Setting is { } setting and not ExperienceSetting.Either)
        {
            items = items.Where(e => e.Setting == setting || e.Setting == ExperienceSetting.Either);
        }

        if (query.Country is { } country)
        {
            items = items.Where(e => e.CountryCode == null || e.CountryCode == country);
        }

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var q = query.Q.Trim().ToLowerInvariant();
            items = items.Where(e => e.Title.ToLower().Contains(q) || e.Summary.ToLower().Contains(q));
        }

        return items;
    }

    private static ExperienceRecord ToRecord(Experience e) => new(
        e.Id, e.Slug, e.Type, e.Title, e.Summary, e.Description, e.Setting, e.DurationMinutes, e.CostLevel,
        e.PriceMin, e.PriceMax, e.Currency, e.CountryCode, e.LocationName, e.PlaceSearch, e.Steps,
        e.SourceProvider, e.SourceExternalId, e.SourceUrl, e.SourceUpdatedAt, e.EditorialRank,
        [.. e.TagCodes(TagVocabularies.Occasion)],
        [.. e.TagCodes(TagVocabularies.Category)],
        [.. e.TagCodes(TagVocabularies.GoodFor)]);
}
