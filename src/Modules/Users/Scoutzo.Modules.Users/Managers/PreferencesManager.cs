using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.Contracts;
using Scoutzo.Modules.Users.Repositories;

namespace Scoutzo.Modules.Users.Managers;

/// <summary>
/// What a user likes: the choices offered, reading and saving (cleaned and checked against the real vocabularies),
/// and the same preferences for other modules (<see cref="IUserPreferencesQueries"/>).
/// </summary>
internal sealed class PreferencesManager(
    IPreferencesRepository preferences,
    IExperienceQueries experiences,
    IMarkets markets,
    TimeProvider time) : IUserPreferencesQueries
{
    public async Task<PreferenceOptionsResponse> GetOptionsAsync(CancellationToken cancellationToken)
    {
        var vocabulary = await experiences.GetVocabularyAsync(cancellationToken);
        return new PreferenceOptionsResponse(
            PreferenceRules.Interests(vocabulary),
            PreferenceRules.Cuisines(vocabulary),
            PreferenceRules.Languages(markets),
            PreferenceRules.MaxInterests,
            PreferenceRules.MaxCuisines,
            PreferenceRules.MaxMovieGenres,
            PreferenceRules.MaxStreamingServices);
    }

    /// <summary>The user's preferences for the API (empty lists and no date until first saved).</summary>
    public async Task<PreferencesResponse> GetForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        ToResponse(await preferences.GetAsync(userId, cancellationToken));

    /// <returns>The saved preferences, or the validation errors (nothing saved).</returns>
    public async Task<(PreferencesResponse? Saved, Dictionary<string, string[]> Errors)> SaveAsync(
        Guid userId, UpdatePreferencesRequest request, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var vocabulary = await experiences.GetVocabularyAsync(cancellationToken);
        var categories = vocabulary.Categories.Select(c => c.Code).ToHashSet();
        var cuisines = vocabulary.Cuisines.Select(c => c.Code).ToHashSet();
        var languages = PreferenceRules.Languages(markets).ToHashSet();

        var interests = PreferenceRules.Clean(request.Interests, "interests", PreferenceRules.MaxInterests,
            categories.Contains, "Unknown interest '{0}'.", errors);
        var cuisineCodes = PreferenceRules.Clean(request.Cuisines, "cuisines", PreferenceRules.MaxCuisines,
            cuisines.Contains, "Unknown cuisine '{0}'.", errors);
        var genres = PreferenceRules.Clean(request.MovieGenres, "movieGenres", PreferenceRules.MaxMovieGenres,
            PreferenceRules.IsGenreCode, "'{0}' isn't a genre code.", errors);
        var movieLanguages = PreferenceRules.Clean(request.MovieLanguages, "movieLanguages", languages.Count,
            languages.Contains, "Unsupported language '{0}'.", errors);

        var services = request.StreamingServices is null
            ? (await preferences.GetAsync(userId, cancellationToken))?.StreamingServices ?? []
            : PreferenceRules.Clean(request.StreamingServices, "streamingServices", PreferenceRules.MaxStreamingServices,
                PreferenceRules.IsProviderId, "'{0}' isn't a streaming service id.", errors);

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var saved = new PreferencesRecord(interests, cuisineCodes, genres, movieLanguages, time.GetUtcNow(), services);
        await preferences.SaveAsync(userId, saved, cancellationToken);
        return (ToResponse(saved), errors);
    }

    /// <summary>For other modules: the saved preferences, or null if the user never saved any.</summary>
    public async Task<UserPreferencesSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        await preferences.GetAsync(userId, cancellationToken) is { } p
            ? new UserPreferencesSnapshot(p.Interests, p.Cuisines, p.MovieGenres, p.MovieLanguages, p.StreamingServices ?? [])
            : null;

    private static PreferencesResponse ToResponse(PreferencesRecord? p) =>
        p is null
            ? new PreferencesResponse([], [], [], [], null, [])
            : new PreferencesResponse(p.Interests, p.Cuisines, p.MovieGenres, p.MovieLanguages, p.UpdatedAt, p.StreamingServices ?? []);
}
