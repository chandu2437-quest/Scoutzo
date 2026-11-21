using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Domain;
using Scoutzo.Modules.Experiences.Infrastructure;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Experiences.Application;

/// <summary>
/// Browsing and lookups over published experiences. The same queries run against SQL Server or, without a
/// database, against the in-memory seed data (<see cref="IExperienceSource"/>).
/// </summary>
internal sealed class ExperiencesService(IExperienceSource source, TimeProvider time) : IExperienceQueries
{
    /// <summary>Surprise me shuffles at most this many candidates.</summary>
    private const int SurprisePoolSize = 200;

    public async Task<PagedResult<ExperienceSummary>> ListAsync(ExperienceQuery query, CancellationToken ct)
    {
        var surprise = query.Occasion == OccasionCodes.SurpriseMe;
        var items = Filter(source.Published(), query, ignoreOccasion: surprise);

        if (surprise)
        {
            // A different mix every day, stable within the day so paging works.
            var day = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).DayNumber;
            var pool = await items.OrderBy(e => e.EditorialRank).Take(SurprisePoolSize).ToListSafeAsync(ct);
            var shuffled = pool.OrderBy(e => StableHash(e.Id, day)).ToList();
            return new PagedResult<ExperienceSummary>(
                [.. shuffled.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(ToSummary)],
                query.Page, query.PageSize, shuffled.Count);
        }

        var total = await items.CountSafeAsync(ct);
        var page = await items.OrderBy(e => e.EditorialRank).ThenBy(e => e.Title)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .ToListSafeAsync(ct);
        return new PagedResult<ExperienceSummary>([.. page.Select(ToSummary)], query.Page, query.PageSize, total);
    }

    public async Task<ExperienceDetails?> GetAsync(Guid id, CancellationToken ct)
    {
        var experience = (await source.Published().Where(e => e.Id == id).ToListSafeAsync(ct)).FirstOrDefault();
        return experience is null ? null : ToDetails(experience);
    }

    public async Task<IReadOnlyList<ExperienceSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        var list = ids.Distinct().ToList();
        return [.. (await source.Published().Where(e => list.Contains(e.Id)).ToListSafeAsync(cancellationToken)).Select(ToSummary)];
    }

    /// <summary>Upper bound on candidates handed to ranking; the curated catalog is far smaller.</summary>
    private const int CandidateLimit = 500;

    public async Task<IReadOnlyList<ExperienceSummary>> GetCandidatesAsync(string? occasion, string? country, CancellationToken cancellationToken)
    {
        var query = new ExperienceQuery(occasion, null, null, null, country, null, 1, CandidateLimit);
        var items = await Filter(source.Published(), query, ignoreOccasion: occasion is null)
            .OrderBy(e => e.EditorialRank).ThenBy(e => e.Title)
            .Take(CandidateLimit)
            .ToListSafeAsync(cancellationToken);
        return [.. items.Select(ToSummary)];
    }

    public ExperienceVocabulary GetVocabulary() => new(
        [.. ReferenceData.Occasions.Select(o => new VocabularyItem(o.Code, o.Name))],
        [.. ReferenceData.Categories.Select(c => new VocabularyItem(c.Code, c.Name))],
        [.. ReferenceData.GoodFor.Select(g => new VocabularyItem(g.Code, g.Name))],
        ReferenceData.Cuisines);

    private static IQueryable<Experience> Filter(IQueryable<Experience> items, ExperienceQuery query, bool ignoreOccasion)
    {
        if (query.Occasion is { } occasion && !ignoreOccasion)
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

    /// <summary>Deterministic across processes and servers (unlike <see cref="HashCode"/>), so every instance shuffles alike.</summary>
    private static int StableHash(Guid id, int day)
    {
        Span<byte> input = stackalloc byte[20];
        id.TryWriteBytes(input);
        BitConverter.TryWriteBytes(input[16..], day);
        return BitConverter.ToInt32(System.Security.Cryptography.SHA256.HashData(input));
    }

    internal static ExperienceSummary ToSummary(Experience e) => new(
        e.Id, e.Slug, e.Type, e.Title, e.Summary, e.Setting, e.DurationMinutes, e.CostLevel,
        Ordered(e.TagCodes(TagVocabularies.Occasion), ReferenceData.Occasions.Select(o => o.Code)),
        Ordered(e.TagCodes(TagVocabularies.Category), ReferenceData.Categories.Select(c => c.Code)),
        Ordered(e.TagCodes(TagVocabularies.GoodFor), ReferenceData.GoodFor.Select(g => g.Code)),
        e.CountryCode, e.LocationName, e.PlaceSearch, e.Steps);

    private static ExperienceDetails ToDetails(Experience e) => new(
        ToSummary(e),
        e.Description,
        e.Currency is null || (e.PriceMin is null && e.PriceMax is null) ? null : new PriceRange(e.PriceMin, e.PriceMax, e.Currency),
        e.SourceProvider == ExperienceSeedData.Provider,
        new ExperienceSource(e.SourceProvider, e.SourceExternalId, e.SourceUrl, e.SourceUpdatedAt));

    /// <summary>Tags in reference-data order, so responses are deterministic whatever order the database returns.</summary>
    private static IReadOnlyList<string> Ordered(IEnumerable<string> codes, IEnumerable<string> referenceOrder)
    {
        var set = codes.ToHashSet();
        return [.. referenceOrder.Where(set.Contains)];
    }
}
