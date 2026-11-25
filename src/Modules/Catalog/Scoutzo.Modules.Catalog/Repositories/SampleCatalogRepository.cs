using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.SharedKernel;

using Scoutzo.Modules.Catalog.BusinessObjects;

namespace Scoutzo.Modules.Catalog.Repositories;

/// <summary>
/// The catalog without a database: deterministic in-memory sample titles, so the API and its tests run without SQL Server.
/// Values are illustrative only (poster paths are placeholders; ratings are approximate). Real titles come from TMDB
/// into SQL Server (<see cref="CatalogRepository"/>); importing needs the database.
/// </summary>
internal sealed class SampleCatalogRepository : ICatalogRepository
{
    // Fixed ids so that other stubs (Availability, Releases, Discovery, ...) and the frontend can refer to them.
    public static readonly Guid HitTheFirstCase = Guid.Parse("01933b5e-0000-7000-8000-000000000001");
    public static readonly Guid Rrr = Guid.Parse("01933b5e-0000-7000-8000-000000000002");
    public static readonly Guid CrashLandingOnYou = Guid.Parse("01933b5e-0000-7000-8000-000000000003");
    public static readonly Guid SquidGame = Guid.Parse("01933b5e-0000-7000-8000-000000000004");
    public static readonly Guid TheMatrix = Guid.Parse("01933b5e-0000-7000-8000-000000000005");
    public static readonly Guid StrangerThings = Guid.Parse("01933b5e-0000-7000-8000-000000000006");
    public static readonly Guid Drishyam2 = Guid.Parse("01933b5e-0000-7000-8000-000000000007");
    public static readonly Guid Vikram = Guid.Parse("01933b5e-0000-7000-8000-000000000008");
    public static readonly Guid Panchayat = Guid.Parse("01933b5e-0000-7000-8000-000000000009");
    public static readonly Guid Jawan = Guid.Parse("01933b5e-0000-7000-8000-00000000000a");

    private static readonly IReadOnlyList<ContentKindItem> Kinds =
    [
        new("movie", "Movie"),
        new("series", "Series"),
    ];

    private static readonly IReadOnlyList<VocabularyItem> Vocabularies =
    [
        new("genre", "Genre", "Broad genre, imported from the metadata provider."),
        new("mood", "Mood", "How a title feels to watch."),
        new("pacing", "Pacing", "How fast the story moves."),
        new("theme", "Theme", "Recurring subjects and ideas."),
        new("tone", "Tone", "The overall attitude of the storytelling."),
        new("audience", "Audience", "Who the title suits best."),
    ];

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<TaxonomyTermItem>> TermsByVocabulary =
        new Dictionary<string, IReadOnlyList<TaxonomyTermItem>>(StringComparer.OrdinalIgnoreCase)
        {
            ["genre"] = Terms(
                ("action", "Action"), ("adventure", "Adventure"), ("animation", "Animation"), ("comedy", "Comedy"),
                ("crime", "Crime"), ("documentary", "Documentary"), ("drama", "Drama"), ("family", "Family"),
                ("fantasy", "Fantasy"), ("history", "History"), ("horror", "Horror"), ("mystery", "Mystery"),
                ("romance", "Romance"), ("science-fiction", "Science Fiction"), ("thriller", "Thriller"), ("war", "War")),
            ["mood"] = Terms(
                ("tense", "Tense"), ("feel-good", "Feel-good"), ("dark", "Dark"), ("heartwarming", "Heartwarming"),
                ("thought-provoking", "Thought-provoking"), ("uplifting", "Uplifting"), ("exciting", "Exciting")),
            ["pacing"] = Terms(("slow-burn", "Slow burn"), ("steady", "Steady"), ("fast-paced", "Fast-paced")),
            ["theme"] = Terms(
                ("revenge", "Revenge"), ("family", "Family"), ("friendship", "Friendship"), ("survival", "Survival"),
                ("justice", "Justice"), ("class-divide", "Class divide"), ("forbidden-love", "Forbidden love"),
                ("investigation", "Investigation"), ("rural-life", "Rural life")),
            ["tone"] = Terms(("gritty", "Gritty"), ("light-hearted", "Light-hearted"), ("serious", "Serious"), ("epic", "Epic")),
            ["audience"] = Terms(("kids", "Kids"), ("family", "Family"), ("teens", "Teens"), ("adults", "Adults")),
        };

    private static readonly IReadOnlyList<StubItem> Items =
    [
        Item(HitTheFirstCase, "movie", "HIT: The First Case", "HIT: The First Case", "te", new DateOnly(2020, 2, 28), 127,
            7.4, 180, 35,
            "A police officer haunted by his past takes on the case of a missing young woman, and the investigation pulls him deeper than he expected.",
            ids: [],
            genres: ["thriller", "crime", "mystery"],
            ai: [("mood", "tense", 0.92), ("pacing", "slow-burn", 0.74), ("theme", "investigation", 0.95)]),
        Item(Rrr, "movie", "RRR", "RRR", "te", new DateOnly(2022, 3, 24), 187,
            7.8, 1500, 60,
            "In 1920s India, two revolutionaries with very different methods form an unlikely friendship before setting out to fight colonial rule.",
            ids: [("tmdb", "movie:579974"), ("imdb", "tt8178634")],
            genres: ["action", "drama", "history"],
            ai: [("mood", "exciting", 0.94), ("pacing", "fast-paced", 0.88), ("theme", "friendship", 0.9), ("tone", "epic", 0.93)]),
        Item(CrashLandingOnYou, "series", "Crash Landing on You", "사랑의 불시착", "ko", new DateOnly(2019, 12, 14), null,
            8.6, 1300, 70,
            "A South Korean heiress paragliding in a storm lands in North Korea, where a stern army officer decides to hide and protect her.",
            ids: [("tmdb", "tv:94796"), ("imdb", "tt10850932")],
            genres: ["drama", "romance", "comedy"],
            ai: [("mood", "heartwarming", 0.91), ("theme", "forbidden-love", 0.89), ("pacing", "steady", 0.7)],
            attributes: new JsonObject { ["seasons"] = 1, ["episodes"] = 16, ["status"] = "ended" }),
        Item(SquidGame, "series", "Squid Game", "오징어 게임", "ko", new DateOnly(2021, 9, 17), null,
            7.9, 15000, 150,
            "Hundreds of people deep in debt accept an invitation to play children's games for a huge cash prize, and losing is deadly.",
            ids: [("tmdb", "tv:93405"), ("imdb", "tt10919420")],
            genres: ["drama", "thriller", "mystery"],
            ai: [("mood", "tense", 0.96), ("theme", "survival", 0.97), ("theme", "class-divide", 0.86), ("tone", "gritty", 0.84)],
            attributes: new JsonObject { ["seasons"] = 3, ["status"] = "ended" }),
        Item(TheMatrix, "movie", "The Matrix", "The Matrix", "en", new DateOnly(1999, 3, 31), 136,
            8.2, 26000, 90,
            "A hacker learns that the world he lives in is a simulation and joins a rebellion against the machines that built it.",
            ids: [("tmdb", "movie:603"), ("imdb", "tt0133093")],
            genres: ["action", "science-fiction"],
            ai: [("mood", "thought-provoking", 0.88), ("pacing", "fast-paced", 0.82)]),
        Item(StrangerThings, "series", "Stranger Things", "Stranger Things", "en", new DateOnly(2016, 7, 15), null,
            8.6, 18000, 120,
            "When a boy vanishes in a small Indiana town, his friends, family and the police are drawn into a mystery involving secret experiments.",
            ids: [("tmdb", "tv:66732"), ("imdb", "tt4574334")],
            genres: ["drama", "fantasy", "mystery", "science-fiction"],
            ai: [("mood", "exciting", 0.85), ("theme", "friendship", 0.93), ("audience", "teens", 0.8)],
            attributes: new JsonObject { ["seasons"] = 5, ["status"] = "ended" }),
        Item(Drishyam2, "movie", "Drishyam 2", "ദൃശ്യം 2", "ml", new DateOnly(2021, 2, 19), 153,
            7.6, 300, 25,
            "Years after a crime that shook his family, a cable-TV operator finds the police reopening the case with new evidence.",
            ids: [],
            genres: ["thriller", "crime", "drama"],
            ai: [("mood", "tense", 0.89), ("pacing", "slow-burn", 0.86), ("theme", "family", 0.9)]),
        Item(Vikram, "movie", "Vikram", "விக்ரம்", "ta", new DateOnly(2022, 6, 3), 174,
            7.5, 400, 30,
            "A special agent investigates a string of masked killings and uncovers a war with a powerful drug syndicate.",
            ids: [],
            genres: ["action", "thriller", "crime"],
            ai: [("mood", "exciting", 0.9), ("tone", "gritty", 0.83), ("theme", "revenge", 0.78)]),
        Item(Panchayat, "series", "Panchayat", "पंचायत", "hi", new DateOnly(2020, 4, 3), null,
            8.7, 200, 28,
            "An engineering graduate with few options takes a job as secretary of a village council office in rural Uttar Pradesh.",
            ids: [],
            genres: ["comedy", "drama"],
            ai: [("mood", "feel-good", 0.93), ("tone", "light-hearted", 0.9), ("theme", "rural-life", 0.96)],
            attributes: new JsonObject { ["seasons"] = 4, ["status"] = "returning" }),
        Item(Jawan, "movie", "Jawan", "जवान", "hi", new DateOnly(2023, 9, 7), 169,
            7.0, 300, 40,
            "A man driven by a personal vendetta sets out to correct wrongs in society, taking on a ruthless arms dealer.",
            ids: [],
            genres: ["action", "thriller"],
            ai: [("mood", "exciting", 0.91), ("pacing", "fast-paced", 0.87), ("theme", "justice", 0.88)]),
    ];

    private static readonly Dictionary<Guid, StubItem> ItemsById = Items.ToDictionary(i => i.Details.Id);

    public Task<PagedResult<CatalogItemSummary>> SearchItemsAsync(CatalogItemQuery query, CancellationToken cancellationToken)
    {
        IEnumerable<StubItem> items = Items;

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var q = query.Q.Trim();
            items = items.Where(i =>
                i.Details.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Details.OriginalTitle.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Kind))
        {
            items = items.Where(i => string.Equals(i.Details.Kind, query.Kind, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Language))
        {
            items = items.Where(i => string.Equals(i.Details.OriginalLanguage, query.Language, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query.Genre))
        {
            items = items.Where(i => i.Details.Genres.Contains(query.Genre, StringComparer.OrdinalIgnoreCase));
        }

        if (query.YearFrom is { } yearFrom)
        {
            items = items.Where(i => i.Details.ReleaseYear >= yearFrom);
        }

        if (query.YearTo is { } yearTo)
        {
            items = items.Where(i => i.Details.ReleaseYear <= yearTo);
        }

        if (query.ReleasedFrom is { } releasedFrom)
        {
            items = items.Where(i => i.Details.ReleaseDate >= releasedFrom);
        }

        if (query.ReleasedTo is { } releasedTo)
        {
            items = items.Where(i => i.Details.ReleaseDate <= releasedTo);
        }

        if (query.MinRating is { } minRating)
        {
            items = items.Where(i => i.Details.VoteAverage >= minRating);
        }

        var sorted = query.Sort switch
        {
            CatalogSort.Rating => items.OrderByDescending(i => i.Details.VoteAverage).ThenByDescending(i => i.Details.VoteCount),
            CatalogSort.Newest => items.OrderByDescending(i => i.Details.ReleaseDate),
            CatalogSort.Title => items.OrderBy(i => i.Details.Title, StringComparer.OrdinalIgnoreCase),
            _ => items.OrderByDescending(i => i.Popularity),
        };

        var matches = sorted.ThenBy(i => i.Details.Id).ToList();
        var page = matches
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(i => i.Summary)
            .ToList();

        return Task.FromResult(new PagedResult<CatalogItemSummary>(page, query.Page, query.PageSize, matches.Count));
    }

    public Task<CatalogItemDetails?> GetItemAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(ItemsById.TryGetValue(id, out var item) ? item.Details : null);

    public Task<IReadOnlyList<ContentKindItem>> GetKindsAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Kinds);

    public Task<IReadOnlyList<VocabularyItem>> GetVocabulariesAsync(CancellationToken cancellationToken) =>
        Task.FromResult(Vocabularies);

    public Task<IReadOnlyList<TaxonomyTermItem>?> GetTermsAsync(string vocabularyCode, CancellationToken cancellationToken) =>
        Task.FromResult(TermsByVocabulary.TryGetValue(vocabularyCode, out var terms) ? terms : null);

    private sealed record StubItem(CatalogItemDetails Details, double Popularity)
    {
        public CatalogItemSummary Summary { get; } = new(
            Details.Id, Details.Kind, Details.Title, Details.OriginalTitle, Details.OriginalLanguage,
            Details.ReleaseYear, Details.PosterPath, Details.VoteAverage, Details.Genres, Details.RuntimeMinutes);
    }

    public Task<IReadOnlyList<CatalogItemSummary>> GetSummariesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<CatalogItemSummary>>([.. ids.Distinct().Where(ItemsById.ContainsKey).Select(id => ItemsById[id].Summary)]);

    public Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken) =>
        Task.FromResult(Items.FirstOrDefault(i => i.Details.ExternalIds.TryGetValue(source, out var v) && v == value)?.Details.Id);

    public Task<string?> GetExternalIdAsync(Guid itemId, string source, CancellationToken cancellationToken) =>
        Task.FromResult(ItemsById.TryGetValue(itemId, out var item) && item.Details.ExternalIds.TryGetValue(source, out var v) ? v : null);

    public Task<CatalogImportResult> UpsertFromProviderAsync(ImportedCatalogItem item, string externalKey, DateTimeOffset now, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("Importing titles needs a database (ConnectionStrings:Scoutzo).");


    private static IReadOnlyList<TaxonomyTermItem> Terms(params (string Code, string DisplayName)[] terms) =>
        [.. terms.Select(t => new TaxonomyTermItem(t.Code, t.DisplayName))];

    private static string DisplayName(string vocabulary, string code) =>
        TermsByVocabulary[vocabulary].Single(t => t.Code == code).DisplayName;

    private static StubItem Item(
        Guid id, string kind, string title, string originalTitle, string language, DateOnly releaseDate, int? runtimeMinutes,
        double voteAverage, int voteCount, double popularity, string overview,
        (string Source, string Value)[] ids,
        string[] genres,
        (string Vocabulary, string Code, double Confidence)[] ai,
        JsonObject? attributes = null)
    {
        var slug = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        var terms = genres
            .Select(g => new CatalogItemTerm("genre", g, DisplayName("genre", g), TermSource.Provider, 1.0))
            .Concat(ai.Select(t => new CatalogItemTerm(t.Vocabulary, t.Code, DisplayName(t.Vocabulary, t.Code), TermSource.Ai, t.Confidence)))
            .ToList();

        var details = new CatalogItemDetails(
            id, kind, title, originalTitle, language, releaseDate.Year,
            PosterPath: $"/stub/posters/{slug}.jpg",
            voteAverage, genres, overview, releaseDate, runtimeMinutes,
            BackdropPath: $"/stub/backdrops/{slug}.jpg",
            voteCount,
            ids.ToDictionary(x => x.Source, x => x.Value),
            terms,
            attributes);

        return new StubItem(details, popularity);
    }
}
