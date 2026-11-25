namespace Scoutzo.Modules.Users.Contracts;

/// <summary>What a user said they like. Every list holds codes and may be empty.</summary>
/// <param name="Interests">Experience category codes (kinds of places and things to do), e.g. "food", "outdoors".</param>
/// <param name="Cuisines">Cuisine codes from the Users module's list, e.g. "south-indian".</param>
/// <param name="MovieGenres">Catalog genre codes, e.g. "thriller".</param>
/// <param name="MovieLanguages">ISO 639-1 codes, e.g. "te".</param>
/// <param name="StreamingServices">The availability feed's provider ids of services the user has, e.g. "8" (Netflix); null = none saved.</param>
public sealed record UserPreferencesSnapshot(
    IReadOnlyList<string> Interests,
    IReadOnlyList<string> Cuisines,
    IReadOnlyList<string> MovieGenres,
    IReadOnlyList<string> MovieLanguages,
    IReadOnlyList<string>? StreamingServices = null);

/// <summary>Read side of a user's preferences for other modules (e.g. Discovery ranks ideas by interests).</summary>
public interface IUserPreferencesQueries
{
    /// <returns>Null when the user hasn't saved preferences (or no database is configured).</returns>
    Task<UserPreferencesSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken);
}
