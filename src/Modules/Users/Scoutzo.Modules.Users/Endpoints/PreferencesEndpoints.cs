using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Users.Application;
using Scoutzo.Modules.Users.Domain;
using Scoutzo.Modules.Users.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Users.Endpoints;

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

internal static class PreferencesEndpoints
{
    public static IEndpointRouteBuilder MapPreferencesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/users/preferences/options", GetOptions)
            .WithTags("Users")
            .WithName("Users_GetPreferenceOptions")
            .WithSummary("The choices offered for each preference (no sign-in needed).");

        var me = endpoints.MapGroup("/api/users/me/preferences").WithTags("Users").RequireAuthorization();

        me.MapGet("/", GetPreferences)
            .WithName("Users_GetPreferences")
            .WithSummary("The signed-in user's preferences (empty lists and a null updatedAt until first saved).");

        me.MapPut("/", UpdatePreferences)
            .WithName("Users_UpdatePreferences")
            .WithSummary("Saves the signed-in user's preferences (replaces all of them).");

        return endpoints;
    }

    private static Ok<PreferenceOptionsResponse> GetOptions(IExperienceQueries experiences, IMarkets markets) =>
        TypedResults.Ok(new PreferenceOptionsResponse(
            PreferenceOptions.Interests(experiences),
            PreferenceOptions.Cuisines(experiences),
            PreferenceOptions.Languages(markets),
            PreferenceOptions.MaxInterests,
            PreferenceOptions.MaxCuisines,
            PreferenceOptions.MaxMovieGenres));

    private static async Task<Ok<PreferencesResponse>> GetPreferences(ICurrentUser current, UsersDbContext db, CancellationToken cancellationToken)
    {
        var userId = current.RequiredUserId;
        var preferences = await db.Preferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        return TypedResults.Ok(ToResponse(preferences));
    }

    private static async Task<Results<Ok<PreferencesResponse>, ValidationProblem>> UpdatePreferences(
        UpdatePreferencesRequest request,
        ICurrentUser current,
        UsersDbContext db,
        IExperienceQueries experiences,
        IMarkets markets,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        var categories = experiences.GetVocabulary().Categories.Select(c => c.Code).ToHashSet();
        var languages = PreferenceOptions.Languages(markets).ToHashSet();
        var cuisines = experiences.GetVocabulary().Cuisines.Select(c => c.Code).ToHashSet();

        var interests = PreferenceOptions.Clean(request.Interests, "interests", PreferenceOptions.MaxInterests,
            categories.Contains, "Unknown interest '{0}'.", errors);
        var cuisineCodes = PreferenceOptions.Clean(request.Cuisines, "cuisines", PreferenceOptions.MaxCuisines,
            cuisines.Contains, "Unknown cuisine '{0}'.", errors);
        var genres = PreferenceOptions.Clean(request.MovieGenres, "movieGenres", PreferenceOptions.MaxMovieGenres,
            PreferenceOptions.IsGenreCode, "'{0}' isn't a genre code.", errors);
        var movieLanguages = PreferenceOptions.Clean(request.MovieLanguages, "movieLanguages", languages.Count,
            languages.Contains, "Unsupported language '{0}'.", errors);

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var userId = current.RequiredUserId;
        var preferences = await db.Preferences.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (preferences is null)
        {
            preferences = new UserPreferences(userId);
            db.Preferences.Add(preferences);
        }

        preferences.Replace(interests, cuisineCodes, genres, movieLanguages, time.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return TypedResults.Ok(ToResponse(preferences));
    }

    private static PreferencesResponse ToResponse(UserPreferences? p) =>
        p is null
            ? new PreferencesResponse([], [], [], [], null)
            : new PreferencesResponse(p.Interests, p.Cuisines, p.MovieGenres, p.MovieLanguages, p.UpdatedAt);
}
