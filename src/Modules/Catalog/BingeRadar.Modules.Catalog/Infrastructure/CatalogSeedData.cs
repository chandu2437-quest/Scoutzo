using BingeRadar.Modules.Catalog.Domain;

namespace BingeRadar.Modules.Catalog.Infrastructure;

/// <summary>
/// Reference data shipped with migrations: content kinds, vocabularies and the fixed taxonomy terms.
/// Ids are explicit and must never be reused; append new terms with new ids. Genres not listed here are
/// created on import.
/// </summary>
internal static class CatalogSeedData
{
    public static readonly ContentKind[] Kinds =
    [
        new("movie", "Movie"),
        new("series", "Series"),
    ];

    public static readonly Vocabulary[] Vocabularies =
    [
        new(Vocabulary.Genre, "Genre", "Broad genre, imported from the metadata provider."),
        new("mood", "Mood", "How a title feels to watch."),
        new("pacing", "Pacing", "How fast the story moves."),
        new("theme", "Theme", "Recurring subjects and ideas."),
        new("tone", "Tone", "The overall attitude of the storytelling."),
        new("audience", "Audience", "Who the title suits best."),
    ];

    private static readonly (int Id, string Vocabulary, string Code, string DisplayName)[] TermRows =
    [
        // Genres: TMDB's movie and TV genres, slugified (TV pairs like "Action & Adventure" are split).
        (1, "genre", "action", "Action"),
        (2, "genre", "adventure", "Adventure"),
        (3, "genre", "animation", "Animation"),
        (4, "genre", "comedy", "Comedy"),
        (5, "genre", "crime", "Crime"),
        (6, "genre", "documentary", "Documentary"),
        (7, "genre", "drama", "Drama"),
        (8, "genre", "family", "Family"),
        (9, "genre", "fantasy", "Fantasy"),
        (10, "genre", "history", "History"),
        (11, "genre", "horror", "Horror"),
        (12, "genre", "music", "Music"),
        (13, "genre", "mystery", "Mystery"),
        (14, "genre", "romance", "Romance"),
        (15, "genre", "science-fiction", "Science Fiction"),
        (16, "genre", "tv-movie", "TV Movie"),
        (17, "genre", "thriller", "Thriller"),
        (18, "genre", "war", "War"),
        (19, "genre", "western", "Western"),
        (20, "genre", "kids", "Kids"),
        (21, "genre", "news", "News"),
        (22, "genre", "reality", "Reality"),
        (23, "genre", "soap", "Soap"),
        (24, "genre", "talk", "Talk"),
        (25, "genre", "politics", "Politics"),

        // Fixed AI taxonomy (layer 3 Enrichment tags only with these).
        (101, "mood", "tense", "Tense"),
        (102, "mood", "feel-good", "Feel-good"),
        (103, "mood", "dark", "Dark"),
        (104, "mood", "heartwarming", "Heartwarming"),
        (105, "mood", "thought-provoking", "Thought-provoking"),
        (106, "mood", "uplifting", "Uplifting"),
        (107, "mood", "exciting", "Exciting"),
        (201, "pacing", "slow-burn", "Slow burn"),
        (202, "pacing", "steady", "Steady"),
        (203, "pacing", "fast-paced", "Fast-paced"),
        (301, "theme", "revenge", "Revenge"),
        (302, "theme", "family", "Family"),
        (303, "theme", "friendship", "Friendship"),
        (304, "theme", "survival", "Survival"),
        (305, "theme", "justice", "Justice"),
        (306, "theme", "class-divide", "Class divide"),
        (307, "theme", "forbidden-love", "Forbidden love"),
        (308, "theme", "investigation", "Investigation"),
        (309, "theme", "rural-life", "Rural life"),
        (401, "tone", "gritty", "Gritty"),
        (402, "tone", "light-hearted", "Light-hearted"),
        (403, "tone", "serious", "Serious"),
        (404, "tone", "epic", "Epic"),
        (501, "audience", "kids", "Kids"),
        (502, "audience", "family", "Family"),
        (503, "audience", "teens", "Teens"),
        (504, "audience", "adults", "Adults"),
    ];

    /// <summary>Anonymous seed objects (EF HasData needs the key, which has a private setter on the entity).</summary>
    public static object[] Terms() =>
        [.. TermRows.Select(t => new { t.Id, VocabularyCode = t.Vocabulary, t.Code, t.DisplayName })];
}
