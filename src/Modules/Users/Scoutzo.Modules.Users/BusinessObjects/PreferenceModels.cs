namespace Scoutzo.Modules.Users.BusinessObjects;

public sealed record PreferenceOption(string Code, string Name);

/// <param name="UpdatedAt">When they were last saved; null if the user never saved preferences (the web offers onboarding).</param>
public sealed record PreferencesResponse(
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> Cuisines,
    IReadOnlyList<string> MovieGenres,
    IReadOnlyList<string> MovieLanguages,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<string>? StreamingServices = null);

/// <summary>
/// Replaces all preferences. A missing or empty list clears that preference, except <paramref name="StreamingServices"/>:
/// missing keeps what was saved (forms that don't show it), empty clears it.
/// </summary>
/// <param name="StreamingServices">Provider ids from <c>GET /api/availability/providers</c>, e.g. "8" (Netflix).</param>
public sealed record UpdatePreferencesRequest(
    IReadOnlyList<string>? Interests,
    IReadOnlyList<string>? Cuisines,
    IReadOnlyList<string>? MovieGenres,
    IReadOnlyList<string>? MovieLanguages,
    IReadOnlyList<string>? StreamingServices = null);

/// <param name="Interests">Kinds of places and things to do (the experience categories).</param>
/// <param name="MovieLanguages">ISO 639-1 codes. Movie genres come from <c>GET /api/catalog/vocabularies/genre/terms</c>.</param>
public sealed record PreferenceOptionsResponse(
    IReadOnlyList<PreferenceOption> Interests,
    IReadOnlyList<PreferenceOption> Cuisines,
    IReadOnlyList<string> MovieLanguages,
    int MaxInterests,
    int MaxCuisines,
    int MaxMovieGenres,
    int MaxStreamingServices = 0);

/// <summary>A user's saved preferences as stored.</summary>
internal sealed record PreferencesRecord(
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> Cuisines,
    IReadOnlyList<string> MovieGenres,
    IReadOnlyList<string> MovieLanguages,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<string>? StreamingServices = null);
