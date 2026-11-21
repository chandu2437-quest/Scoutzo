namespace Scoutzo.Modules.Users.BusinessObjects;

public sealed record PreferenceOption(string Code, string Name);

/// <param name="UpdatedAt">When they were last saved; null if the user never saved preferences (the web offers onboarding).</param>
public sealed record PreferencesResponse(
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> Cuisines,
    IReadOnlyList<string> MovieGenres,
    IReadOnlyList<string> MovieLanguages,
    DateTimeOffset? UpdatedAt);

/// <summary>Replaces all preferences. A missing or empty list clears that preference.</summary>
public sealed record UpdatePreferencesRequest(
    IReadOnlyList<string>? Interests,
    IReadOnlyList<string>? Cuisines,
    IReadOnlyList<string>? MovieGenres,
    IReadOnlyList<string>? MovieLanguages);

/// <param name="Interests">Kinds of places and things to do (the experience categories).</param>
/// <param name="MovieLanguages">ISO 639-1 codes. Movie genres come from <c>GET /api/catalog/vocabularies/genre/terms</c>.</param>
public sealed record PreferenceOptionsResponse(
    IReadOnlyList<PreferenceOption> Interests,
    IReadOnlyList<PreferenceOption> Cuisines,
    IReadOnlyList<string> MovieLanguages,
    int MaxInterests,
    int MaxCuisines,
    int MaxMovieGenres);

/// <summary>A user's saved preferences as stored.</summary>
internal sealed record PreferencesRecord(
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> Cuisines,
    IReadOnlyList<string> MovieGenres,
    IReadOnlyList<string> MovieLanguages,
    DateTimeOffset UpdatedAt);
