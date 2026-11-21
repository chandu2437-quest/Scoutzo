using Scoutzo.Modules.Experiences.Contracts;

namespace Scoutzo.Modules.Experiences.BusinessObjects;

/// <summary>A homepage occasion card.</summary>
/// <param name="IsDiscoveryMode">True for "Surprise me": it mixes every occasion instead of filtering by one.</param>
public sealed record Occasion(string Code, string Name, string Tagline, bool IsDiscoveryMode);

/// <summary>A tag value with its display name (a category, or who an experience suits).</summary>
public sealed record TagValue(string Code, string Name);

public sealed record ExperienceTags(IReadOnlyList<TagValue> Categories, IReadOnlyList<TagValue> GoodFor);

/// <summary>Fixed reference data. Codes are stable API values; add new ones, never rename.</summary>
internal static class ReferenceData
{
    /// <summary>The provider id of Scoutzo's own editorial ideas (stored data: never rename).</summary>
    public const string EditorialProvider = "quest";

    public static readonly IReadOnlyList<Occasion> Occasions =
    [
        new(OccasionCodes.Tonight, "Tonight", "Unwind after your day", false),
        new(OccasionCodes.Weekend, "Weekend", "Make the most of your days off", false),
        new(OccasionCodes.MovieNight, "Movie Night", "At home or on the big screen", false),
        new(OccasionCodes.DateNight, "Date Night", "Something special for two", false),
        new(OccasionCodes.StayIn, "Stay In", "Cosy ideas without leaving home", false),
        new(OccasionCodes.Vacation, "Vacation", "Ideas for your next getaway", false),
        new(OccasionCodes.SurpriseMe, "Surprise Me", "Let Scoutzo pick something new", true),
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

    /// <summary>For preferences and for narrowing restaurant searches (India and US focus). Search terms are plain words.</summary>
    public static readonly IReadOnlyList<CuisineItem> Cuisines =
    [
        new("south-indian", "South Indian", "South Indian"),
        new("north-indian", "North Indian", "North Indian"),
        new("biryani", "Biryani & Hyderabadi", "biryani"),
        new("andhra", "Andhra & Telangana", "Andhra"),
        new("street-food", "Street food & chaat", "street food"),
        new("chinese", "Chinese & Indo-Chinese", "Chinese"),
        new("italian", "Italian & pizza", "Italian"),
        new("continental", "Continental", "continental"),
        new("japanese", "Japanese & sushi", "Japanese"),
        new("korean", "Korean", "Korean"),
        new("thai", "Thai & Southeast Asian", "Thai"),
        new("mexican", "Mexican", "Mexican"),
        new("middle-eastern", "Middle Eastern & shawarma", "Middle Eastern"),
        new("american", "Burgers & American", "burger"),
        new("seafood", "Seafood", "seafood"),
        new("bbq", "Barbecue & grills", "barbecue"),
        new("healthy", "Healthy & salads", "healthy"),
        new("cafe", "Cafés & bakeries", "cafe"),
        new("desserts", "Desserts & ice cream", "dessert"),
        new("vegetarian", "Pure vegetarian", "pure vegetarian"),
    ];

    public static bool IsOccasion(string code) => Occasions.Any(o => o.Code == code);

    public static bool IsCategory(string code) => Categories.Any(c => c.Code == code);

    public static bool IsGoodFor(string code) => GoodFor.Any(g => g.Code == code);
}
