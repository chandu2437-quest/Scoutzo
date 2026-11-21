using System.Text.RegularExpressions;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Discovery.BusinessObjects;

namespace Scoutzo.Modules.Discovery.Managers;

/// <summary>
/// Narrows a restaurant search to one cuisine: "restaurants" → "South Indian restaurants", "rooftop restaurant" →
/// "rooftop South Indian restaurant". Searches that aren't for a restaurant (a park, a cinema, a dessert shop) are left alone.
/// The web shows cuisine choices only for ideas this applies to (a place search or step that names a restaurant).
/// </summary>
internal static partial class CuisineSearch
{
    public static bool Applies(string placeSearch) => Restaurant().IsMatch(placeSearch);

    public static string Apply(string placeSearch, CuisineItem? cuisine) =>
        cuisine is null ? placeSearch : Restaurant().Replace(placeSearch, m => $"{cuisine.SearchTerm} {m.Value}", 1);

    /// <summary>The cuisine for a code (case-insensitive), or null for none/unknown.</summary>
    public static CuisineItem? Find(ExperienceVocabulary vocabulary, string? code) =>
        string.IsNullOrWhiteSpace(code)
            ? null
            : vocabulary.Cuisines.FirstOrDefault(c => string.Equals(c.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"\brestaurants?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Restaurant();
}
