using System.Text.RegularExpressions;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Experiences.Contracts;

using Scoutzo.Modules.Users.BusinessObjects;

namespace Scoutzo.Modules.Users.Managers;

/// <summary>
/// The choices for each preference and the rules for saving them. Interests are the Experiences categories (so Discovery
/// can rank by them), languages are the markets' languages, movie genres are catalog genre codes (offered from the
/// catalog by the web app), and cuisines come from the Experiences vocabulary (Discovery uses them to narrow restaurant searches).
/// </summary>
internal static partial class PreferenceRules
{
    public const int MaxInterests = 10; // Discovery accepts at most 10 interests.
    public const int MaxCuisines = 12;
    public const int MaxMovieGenres = 12;

    /// <summary>Provider ids (a service and its plans, e.g. Netflix and Netflix with ads, are separate ids).</summary>
    public const int MaxStreamingServices = 30;

    /// <summary>The availability feed's provider ids are numbers (TMDB's).</summary>
    public static bool IsProviderId(string id) => id.Length is > 0 and <= 10 && id.All(char.IsAsciiDigit);

    public static IReadOnlyList<PreferenceOption> Cuisines(ExperienceVocabulary vocabulary) =>
        [.. vocabulary.Cuisines.Select(c => new PreferenceOption(c.Code, c.Name))];

    public static IReadOnlyList<PreferenceOption> Interests(ExperienceVocabulary vocabulary) =>
        [.. vocabulary.Categories.Select(c => new PreferenceOption(c.Code, c.Name))];

    public static IReadOnlyList<string> Languages(IMarkets markets) =>
        [.. markets.All.SelectMany(m => m.Languages).Distinct()];

    /// <summary>Trimmed, lower-case, distinct codes in the order given; errors added under <paramref name="field"/>.</summary>
    public static IReadOnlyList<string> Clean(
        IReadOnlyList<string>? values, string field, int max, Func<string, bool> isKnown, string unknownMessage, Dictionary<string, string[]> errors)
    {
        var codes = (values ?? []).Select(v => (v ?? "").Trim().ToLowerInvariant()).Where(v => v.Length > 0).Distinct().ToList();
        if (codes.Count > max)
        {
            errors[field] = [$"Choose at most {max}."];
        }
        else if (codes.FirstOrDefault(c => !isKnown(c)) is { } unknown)
        {
            errors[field] = [string.Format(System.Globalization.CultureInfo.InvariantCulture, unknownMessage, unknown)];
        }

        return codes;
    }

    /// <summary>Catalog genre codes are slugs (e.g. "science-fiction").</summary>
    public static bool IsGenreCode(string code) => GenreCode().IsMatch(code);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$", RegexOptions.CultureInvariant)]
    private static partial Regex GenreCode();
}
