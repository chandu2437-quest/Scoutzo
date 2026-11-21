namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>A kind of place to do something: what to search for, and the local hours it suits (end exclusive; may pass midnight).</summary>
/// <param name="Code">The Experiences category code it stands for (e.g. "culture"), so preferences and ideas map onto it.</param>
internal sealed record ActivityKind(string Code, string Name, string Phrase, int From, int To)
{
    public bool Suits(int hour) => From < To ? hour >= From && hour < To : hour >= From || hour < To;
}

/// <summary>The kinds of places to do things, shared by Home's "Things to do" row and the Activities page.</summary>
internal static class ActivityKinds
{
    public static readonly IReadOnlyList<ActivityKind> All =
    [
        new("outdoors", "Parks", "park", 6, 19),
        new("culture", "Museums and galleries", "museum", 10, 18),
        new("games", "Games and bowling", "bowling alley", 11, 23),
        new("social", "Board game cafés", "board game cafe", 11, 23),
        new("active", "Sports and fitness", "sports complex", 6, 21),
        new("creative", "Art and craft workshops", "art workshop", 10, 20),
        new("wellness", "Spas and wellness", "spa", 9, 21),
        new("learning", "Workshops and classes", "workshop", 9, 20),
        new("music", "Live music", "live music venue", 18, 24),
        new("movies", "Cinemas", "movie theater", 10, 24),
        new("nightlife", "Nightlife", "lounge bar", 19, 2),
    ];

    /// <summary>When nothing personal fits: what suits each part of the day, best first.</summary>
    private static readonly string[] Morning = ["outdoors", "active"];
    private static readonly string[] Day = ["culture", "games", "outdoors"];
    private static readonly string[] Evening = ["games", "movies", "music"];
    private static readonly string[] Late = ["movies", "nightlife"];

    public static ActivityKind? Find(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : All.FirstOrDefault(k => string.Equals(k.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>A sensible kind for the local hour (cinemas as the last resort).</summary>
    public static ActivityKind DefaultFor(int hour)
    {
        var order = hour switch
        {
            >= 6 and < 10 => Morning,
            >= 10 and < 17 => Day,
            >= 17 and < 22 => Evening,
            _ => Late,
        };
        return order.Select(c => All.First(k => k.Code == c)).FirstOrDefault(k => k.Suits(hour)) ?? All.First(k => k.Code == "movies");
    }
}
