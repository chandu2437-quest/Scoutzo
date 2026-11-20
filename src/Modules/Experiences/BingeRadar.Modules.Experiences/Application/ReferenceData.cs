using BingeRadar.Modules.Experiences.Contracts;

namespace BingeRadar.Modules.Experiences.Application;

/// <summary>A homepage occasion card.</summary>
/// <param name="IsDiscoveryMode">True for "Surprise me": it mixes every occasion instead of filtering by one.</param>
public sealed record Occasion(string Code, string Name, string Tagline, bool IsDiscoveryMode);

/// <summary>A tag value with its display name (a category, or who an experience suits).</summary>
public sealed record TagValue(string Code, string Name);

public sealed record ExperienceTags(IReadOnlyList<TagValue> Categories, IReadOnlyList<TagValue> GoodFor);

/// <summary>Fixed reference data. Codes are stable API values; add new ones, never rename.</summary>
internal static class ReferenceData
{
    public static readonly IReadOnlyList<Occasion> Occasions =
    [
        new(OccasionCodes.Tonight, "Tonight", "Unwind after your day", false),
        new(OccasionCodes.Weekend, "Weekend", "Make the most of your days off", false),
        new(OccasionCodes.MovieNight, "Movie Night", "At home or on the big screen", false),
        new(OccasionCodes.DateNight, "Date Night", "Something special for two", false),
        new(OccasionCodes.StayIn, "Stay In", "Cosy ideas without leaving home", false),
        new(OccasionCodes.Vacation, "Vacation", "Ideas for your next getaway", false),
        new(OccasionCodes.SurpriseMe, "Surprise Me", "Let Quest pick something new", true),
    ];

    public static readonly IReadOnlyList<TagValue> Categories =
    [
        new("food", "Food & drink"),
        new("snacks", "Snacks & street food"),
        new("movies", "Movies & shows"),
        new("outdoors", "Outdoors"),
        new("active", "Active"),
        new("culture", "Culture"),
        new("music", "Music"),
        new("games", "Games"),
        new("creative", "Creative"),
        new("wellness", "Wellness"),
        new("learning", "Learning"),
        new("nightlife", "Nightlife"),
        new("social", "Social"),
        new("travel", "Travel"),
    ];

    public static readonly IReadOnlyList<TagValue> GoodFor =
    [
        new("solo", "Solo"),
        new("couple", "Couples"),
        new("friends", "Friends"),
        new("family", "Family"),
    ];

    public static bool IsOccasion(string code) => Occasions.Any(o => o.Code == code);

    public static bool IsCategory(string code) => Categories.Any(c => c.Code == code);

    public static bool IsGoodFor(string code) => GoodFor.Any(g => g.Code == code);
}
