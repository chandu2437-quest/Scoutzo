using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Collections.BusinessObjects;
using Scoutzo.Modules.Collections.Managers;
using Scoutzo.Modules.Collections.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Collections.Endpoints.Dtos;
using Scoutzo.Modules.Collections.Endpoints.Mappings;

namespace Scoutzo.Modules.Collections.Endpoints;

public sealed record CreateCollectionRequest(string? Name);

public sealed record RenameCollectionRequest(string? Name);

public sealed record AddItemRequest(SavedItemType? ItemType, Guid? ItemId);

internal static class CollectionsEndpoints
{
    public static IEndpointRouteBuilder MapCollectionsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/collections").WithTags("Collections").RequireAuthorization();

        group.MapGet("/", List)
            .WithName("Collections_List")
            .WithSummary("The signed-in user's collections (the Watchlist first), with item counts and preview posters.");

        group.MapPost("/", Create)
            .WithName("Collections_Create")
            .WithSummary("Creates a named collection. 409 for a duplicate name; 403 when the collection limit is reached.");

        group.MapGet("/membership", Membership)
            .WithName("Collections_Membership")
            .WithSummary("Which of the user's collections hold an item (for 'Save to…' menus).");

        group.MapGet("/{id:guid}", Get)
            .WithName("Collections_Get")
            .WithSummary("One collection with its items, newest first.");

        group.MapPatch("/{id:guid}", Rename)
            .WithName("Collections_Rename")
            .WithSummary("Renames a collection (not the Watchlist).");

        group.MapDelete("/{id:guid}", Delete)
            .WithName("Collections_Delete")
            .WithSummary("Deletes a collection and its items (not the Watchlist).");

        group.MapPost("/{id:guid}/items", AddItem)
            .WithName("Collections_AddItem")
            .WithSummary("Saves an item to a collection. 409 if it's already there; 403 when the item limit is reached.");

        group.MapDelete("/{id:guid}/items/{itemType}/{itemId:guid}", RemoveItem)
            .WithName("Collections_RemoveItem")
            .WithSummary("Removes an item from a collection.");

        return endpoints;
    }

    private static async Task<Ok<IReadOnlyList<CollectionSummaryDto>>> List(ICurrentUser user, CollectionsManager service, CancellationToken ct) =>
        TypedResults.Ok<IReadOnlyList<CollectionSummaryDto>>([.. (await service.ListAsync(user.RequiredUserId, ct)).Select(c => c.ToDto())]);

    private static async Task<Results<Created<CollectionSummaryDto>, ValidationProblem, ProblemHttpResult>> Create(
        CreateCollectionRequest request, ICurrentUser user, CollectionsManager service, CancellationToken ct)
    {
        var result = await service.CreateAsync(user.RequiredUserId, request.Name, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Created($"/api/collections/{result.Value!.Id}", result.Value.ToDto()),
            Outcome.Invalid => Invalid("name", result.Error!),
            _ => Problem(result.Outcome, result.Error!),
        };
    }

    private static async Task<Results<Ok<IReadOnlyList<CollectionMembershipDto>>, ValidationProblem>> Membership(
        ICurrentUser user, CollectionsManager service, CancellationToken ct, string? itemType = null, Guid? itemId = null)
    {
        var errors = new Dictionary<string, string[]>();
        var type = QueryValues.ParseEnum<SavedItemType>(itemType, "itemType", errors, SavedItemType.Title);
        if (itemId is null)
        {
            errors["itemId"] = ["itemId is required."];
        }

        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return TypedResults.Ok<IReadOnlyList<CollectionMembershipDto>>([.. (await service.MembershipAsync(user.RequiredUserId, type!.Value, itemId!.Value, ct)).Select(m => m.ToDto())]);
    }

    private static async Task<Results<Ok<CollectionDetailsDto>, NotFound, ValidationProblem>> Get(
        Guid id, ICurrentUser user, CollectionsManager service, CancellationToken ct, int page = 1, int pageSize = Paging.DefaultPageSize)
    {
        var errors = new Dictionary<string, string[]>();
        Paging.Validate(page, pageSize, errors);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var result = await service.GetAsync(user.RequiredUserId, id, page, pageSize, ct);
        return result.Outcome == Outcome.Ok ? TypedResults.Ok(result.Value!.ToDto()) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<CollectionSummaryDto>, NotFound, ValidationProblem, ProblemHttpResult>> Rename(
        Guid id, RenameCollectionRequest request, ICurrentUser user, CollectionsManager service, CancellationToken ct)
    {
        var result = await service.RenameAsync(user.RequiredUserId, id, request.Name, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Ok(result.Value!.ToDto()),
            Outcome.NotFound => TypedResults.NotFound(),
            Outcome.Invalid => Invalid("name", result.Error!),
            _ => Problem(result.Outcome, result.Error!),
        };
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> Delete(
        Guid id, ICurrentUser user, CollectionsManager service, CancellationToken ct) =>
        await service.DeleteAsync(user.RequiredUserId, id, ct) switch
        {
            Outcome.Ok => TypedResults.NoContent(),
            Outcome.NotFound => TypedResults.NotFound(),
            _ => TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["id"] = ["The Watchlist can't be deleted."] }),
        };

    private static async Task<Results<Created<SavedItemDto>, NotFound, ValidationProblem, ProblemHttpResult>> AddItem(
        Guid id, AddItemRequest request, ICurrentUser user, CollectionsManager service, CancellationToken ct)
    {
        var result = await service.AddItemAsync(user.RequiredUserId, id, request.ItemType, request.ItemId, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Created($"/api/collections/{id}", result.Value!.ToDto()),
            Outcome.NotFound => TypedResults.NotFound(),
            Outcome.Invalid => Invalid("itemId", result.Error!),
            _ => Problem(result.Outcome, result.Error!),
        };
    }

    private static async Task<Results<NoContent, NotFound, ValidationProblem>> RemoveItem(
        Guid id, string itemType, Guid itemId, ICurrentUser user, CollectionsManager service, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var type = QueryValues.ParseEnum<SavedItemType>(itemType, "itemType", errors);
        if (type is null)
        {
            return TypedResults.ValidationProblem(errors);
        }

        return await service.RemoveItemAsync(user.RequiredUserId, id, type.Value, itemId, ct) == Outcome.Ok
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static ValidationProblem Invalid(string field, string error) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [error] });

    /// <summary>Duplicate → 409; limit reached → 403 with <c>code: limit_reached</c> (a future paid tier raises limits).</summary>
    private static ProblemHttpResult Problem(Outcome outcome, string error) => outcome == Outcome.LimitReached
        ? TypedResults.Problem(
            title: "Limit reached", detail: error, statusCode: StatusCodes.Status403Forbidden,
            extensions: new Dictionary<string, object?> { ["code"] = "limit_reached" })
        : TypedResults.Problem(title: error, statusCode: StatusCodes.Status409Conflict);
}
