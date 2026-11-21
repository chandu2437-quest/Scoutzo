using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Repositories;
using Scoutzo.SharedKernel;

namespace Scoutzo.Modules.Experiences.Managers;

/// <summary>Browsing and lookups over published experiences, and the experience vocabulary for other modules.</summary>
internal sealed class ExperiencesManager(IExperiencesRepository experiences, TimeProvider time) : IExperienceQueries
{
    /// <summary>Surprise me shuffles at most this many candidates.</summary>
    private const int SurprisePoolSize = 200;

    /// <summary>Upper bound on candidates handed to ranking; the curated catalog is far smaller.</summary>
    private const int CandidateLimit = 500;

    public async Task<PagedResult<ExperienceSummary>> ListAsync(ExperienceQuery query, CancellationToken ct)
    {
        if (query.Occasion == OccasionCodes.SurpriseMe)
        {
            // A different mix every day, stable within the day so paging works.
            var day = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).DayNumber;
            var pool = await experiences.TopAsync(query, anyOccasion: true, SurprisePoolSize, ct);
            var shuffled = pool.OrderBy(e => StableHash(e.Id, day)).ToList();
            return new PagedResult<ExperienceSummary>(
                [.. shuffled.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(ToSummary)],
                query.Page, query.PageSize, shuffled.Count);
        }

        var (total, page) = await experiences.SearchAsync(query, anyOccasion: false, (query.Page - 1) * query.PageSize, query.PageSize, ct);
        return new PagedResult<ExperienceSummary>([.. page.Select(ToSummary)], query.Page, query.PageSize, total);
    }

    public async Task<ExperienceDetails?> GetAsync(Guid id, CancellationToken ct) =>
        (await experiences.GetManyAsync([id], ct)).FirstOrDefault() is { } experience ? ToDetails(experience) : null;

    public async Task<IReadOnlyList<ExperienceSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        [.. (await experiences.GetManyAsync(ids, cancellationToken)).Select(ToSummary)];

    public async Task<IReadOnlyList<ExperienceSummary>> GetCandidatesAsync(string? occasion, string? country, CancellationToken cancellationToken)
    {
        var query = new ExperienceQuery(occasion, null, null, null, country, null, 1, CandidateLimit);
        return [.. (await experiences.TopAsync(query, anyOccasion: occasion is null, CandidateLimit, cancellationToken)).Select(ToSummary)];
    }

    public Task<ExperienceVocabulary> GetVocabularyAsync(CancellationToken cancellationToken) => Task.FromResult(new ExperienceVocabulary(
        [.. ReferenceData.Occasions.Select(o => new VocabularyItem(o.Code, o.Name))],
        [.. ReferenceData.Categories.Select(c => new VocabularyItem(c.Code, c.Name))],
        [.. ReferenceData.GoodFor.Select(g => new VocabularyItem(g.Code, g.Name))],
        ReferenceData.Cuisines));

    /// <summary>Deterministic across processes and servers (unlike <see cref="HashCode"/>), so every instance shuffles alike.</summary>
    private static int StableHash(Guid id, int day)
    {
        Span<byte> input = stackalloc byte[20];
        id.TryWriteBytes(input);
        BitConverter.TryWriteBytes(input[16..], day);
        return BitConverter.ToInt32(System.Security.Cryptography.SHA256.HashData(input));
    }

    private static ExperienceSummary ToSummary(ExperienceRecord e) => new(
        e.Id, e.Slug, e.Type, e.Title, e.Summary, e.Setting, e.DurationMinutes, e.CostLevel,
        Ordered(e.Occasions, ReferenceData.Occasions.Select(o => o.Code)),
        Ordered(e.Categories, ReferenceData.Categories.Select(c => c.Code)),
        Ordered(e.GoodFor, ReferenceData.GoodFor.Select(g => g.Code)),
        e.CountryCode, e.LocationName, e.PlaceSearch, e.Steps);

    private static ExperienceDetails ToDetails(ExperienceRecord e) => new(
        ToSummary(e),
        e.Description,
        e.Currency is null || (e.PriceMin is null && e.PriceMax is null) ? null : new PriceRange(e.PriceMin, e.PriceMax, e.Currency),
        e.SourceProvider == ReferenceData.EditorialProvider,
        new ExperienceSource(e.SourceProvider, e.SourceExternalId, e.SourceUrl, e.SourceUpdatedAt));

    /// <summary>Tags in reference-data order, so responses are deterministic whatever order the database returns.</summary>
    private static IReadOnlyList<string> Ordered(IEnumerable<string> codes, IEnumerable<string> referenceOrder)
    {
        var set = codes.ToHashSet();
        return [.. referenceOrder.Where(set.Contains)];
    }
}
