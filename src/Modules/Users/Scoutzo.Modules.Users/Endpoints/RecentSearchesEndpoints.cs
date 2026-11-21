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

internal static class RecentSearchesEndpoints
{
    public static IEndpointRouteBuilder MapRecentSearchesEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/users/me/recent-searches").WithTags("Users").RequireAuthorization();

        group.MapGet("/", List)
            .WithName("Users_ListRecentSearches")
            .WithSummary("The signed-in user's recent searches, newest first (at most 20).");

        group.MapPost("/", Record)
            .WithName("Users_RecordSearch")
            .WithSummary("Remembers a search (kind: cuisine, area, idea or movie). A repeat moves it to the top.");

        group.MapDelete("/{id:guid}", Delete)
            .WithName("Users_DeleteRecentSearch")
            .WithSummary("Forgets one search. 404 if it isn't there.");

        group.MapDelete("/", Clear)
            .WithName("Users_ClearRecentSearches")
            .WithSummary("Forgets all of the user's searches.");

        return endpoints;
    }

    private static async Task<Ok<RecentSearchesResponseDto>> List(ICurrentUser current, RecentSearchesManager searches, CancellationToken cancellationToken) =>
        TypedResults.Ok((await searches.ListAsync(current.RequiredUserId, cancellationToken)).ToDto());

    private static async Task<Results<NoContent, ValidationProblem>> Record(
        RecordSearchRequestDto request, ICurrentUser current, RecentSearchesManager searches, CancellationToken cancellationToken)
    {
        var errors = await searches.RecordFromRequestAsync(current.RequiredUserId, request.ToModel(), cancellationToken);
        return errors.Count > 0 ? TypedResults.ValidationProblem(errors) : TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound>> Delete(Guid id, ICurrentUser current, RecentSearchesManager searches, CancellationToken cancellationToken) =>
        await searches.DeleteAsync(current.RequiredUserId, id, cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<NoContent> Clear(ICurrentUser current, RecentSearchesManager searches, CancellationToken cancellationToken)
    {
        await searches.ClearAsync(current.RequiredUserId, cancellationToken);
        return TypedResults.NoContent();
    }
}
