using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Users.BusinessObjects;
using Scoutzo.Modules.Users.Managers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Users.Endpoints.Dtos;
using Scoutzo.Modules.Users.Endpoints.Mappings;

namespace Scoutzo.Modules.Users.Endpoints;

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

    private static async Task<Ok<PreferenceOptionsResponseDto>> GetOptions(PreferencesManager preferences, CancellationToken cancellationToken) =>
        TypedResults.Ok((await preferences.GetOptionsAsync(cancellationToken)).ToDto());

    private static async Task<Ok<PreferencesResponseDto>> GetPreferences(
        ICurrentUser current, PreferencesManager preferences, CancellationToken cancellationToken) =>
        TypedResults.Ok((await preferences.GetForUserAsync(current.RequiredUserId, cancellationToken)).ToDto());

    private static async Task<Results<Ok<PreferencesResponseDto>, ValidationProblem>> UpdatePreferences(
        UpdatePreferencesRequestDto request, ICurrentUser current, PreferencesManager preferences, CancellationToken cancellationToken)
    {
        var (saved, errors) = await preferences.SaveAsync(current.RequiredUserId, request.ToModel(), cancellationToken);
        return saved is null ? TypedResults.ValidationProblem(errors) : TypedResults.Ok(saved.ToDto());
    }
}
