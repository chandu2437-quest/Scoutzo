using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Managers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.Modules.Plans.Endpoints.Dtos;
using Scoutzo.Modules.Plans.Endpoints.Mappings;

namespace Scoutzo.Modules.Plans.Endpoints;

internal static class PlansEndpoints
{
    public static IEndpointRouteBuilder MapPlansEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/plans").WithTags("Plans").RequireAuthorization();

        group.MapGet("/", List)
            .WithName("Plans_List")
            .WithSummary("The signed-in user's plans. view: all (default) | upcoming | drafts | past.");

        group.MapPost("/", Create)
            .WithName("Plans_Create")
            .WithSummary("Creates a draft plan in a time zone, optionally for an occasion and dates. 403 when the plan limit is reached.");

        group.MapGet("/{id:guid}", Get)
            .WithName("Plans_Get")
            .WithSummary("One plan with its items in order.");

        group.MapPatch("/{id:guid}", Update)
            .WithName("Plans_Update")
            .WithSummary("Changes title, notes, dates, budget, currency, time zone or status. Only the fields sent change.");

        group.MapDelete("/{id:guid}", Delete)
            .WithName("Plans_Delete")
            .WithSummary("Deletes a plan and its items.");

        group.MapPost("/{id:guid}/items", AddItem)
            .WithName("Plans_AddItem")
            .WithSummary("Adds an idea, a title or a custom item, optionally with a local time. Timing an item on an undated plan dates the plan.");

        group.MapPut("/{id:guid}/items/{itemId:guid}", UpdateItem)
            .WithName("Plans_UpdateItem")
            .WithSummary("Replaces an item's time, cost, notes (and title for custom items).");

        group.MapDelete("/{id:guid}/items/{itemId:guid}", RemoveItem)
            .WithName("Plans_RemoveItem")
            .WithSummary("Removes an item from a plan.");

        group.MapPut("/{id:guid}/items/{itemId:guid}/place", SetItemPlace)
            .WithName("Plans_SetItemPlace")
            .WithSummary("Sets where a step happens (a place id and/or its name). The step keeps its title and time.");

        group.MapDelete("/{id:guid}/items/{itemId:guid}/place", ClearItemPlace)
            .WithName("Plans_ClearItemPlace")
            .WithSummary("Removes a step's place.");

        group.MapPost("/{id:guid}/items/{itemId:guid}/use-as-place", UseAsPlace)
            .WithName("Plans_UseAsPlace")
            .WithSummary("Moves one of your own steps onto another step as its place, then removes it.");

        group.MapPost("/{id:guid}/share", Share)
            .WithName("Plans_Share")
            .WithSummary("Creates (or returns) a read-only share link token for the plan.");

        group.MapDelete("/{id:guid}/share", Unshare)
            .WithName("Plans_Unshare")
            .WithSummary("Turns the plan's share link off; old links stop working.");

        // Anyone with the link (no sign-in): the unguessable token is the permission. Read-only, no personal details.
        endpoints.MapGet("/api/shared/plans/{token}", GetShared)
            .WithTags("Plans")
            .WithName("Plans_GetShared")
            .WithSummary("A shared plan, read-only: title, dates and steps with places. No notes, costs, budget or owner.");

        group.MapPost("/{id:guid}/items/reorder", Reorder)
            .WithName("Plans_ReorderItems")
            .WithSummary("Puts the plan's items in a new order (all items, each once), in one transaction.");

        return endpoints;
    }

    private static async Task<Results<Ok<IReadOnlyList<PlanSummaryDto>>, ValidationProblem>> List(
        ICurrentUser user, PlansManager plans, CancellationToken ct, string? view = null)
    {
        var errors = new Dictionary<string, string[]>();
        var parsed = QueryValues.ParseEnum<PlanView>(view, "view", errors, PlanView.All);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok<IReadOnlyList<PlanSummaryDto>>([.. (await plans.ListAsync(user.RequiredUserId, parsed!.Value, ct)).Select(p => p.ToDto())]);
    }

    private static async Task<Results<Created<PlanDetailsDto>, ValidationProblem, ProblemHttpResult>> Create(
        CreatePlanRequestDto body, ICurrentUser user, PlansManager plans, CancellationToken ct)
    {
        var request = body.ToModel();
        var result = await plans.CreateAsync(user.RequiredUserId, request, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Created($"/api/plans/{result.Value!.Plan.Id}", result.Value.ToDto()),
            Outcome.Invalid => Invalid(result),
            _ => Problem(result),
        };
    }

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound>> Get(Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.GetAsync(user.RequiredUserId, id, ct) is { } plan ? TypedResults.Ok(plan.ToDto()) : TypedResults.NotFound();

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound, ValidationProblem, ProblemHttpResult>> Update(
        Guid id, UpdatePlanRequestDto request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.UpdateAsync(user.RequiredUserId, id, request.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<NoContent, NotFound>> Delete(Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.DeleteAsync(user.RequiredUserId, id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Created<PlanItemViewDto>, NotFound, ValidationProblem, ProblemHttpResult>> AddItem(
        Guid id, AddPlanItemRequestDto body, ICurrentUser user, PlansManager plans, CancellationToken ct)
    {
        var request = body.ToModel();
        var result = await plans.AddItemAsync(user.RequiredUserId, id, request, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Created($"/api/plans/{id}", result.Value!.ToDto()),
            Outcome.NotFound => TypedResults.NotFound(),
            Outcome.Invalid => Invalid(result),
            _ => Problem(result),
        };
    }

    private static async Task<Results<Ok<PlanItemViewDto>, NotFound, ValidationProblem, ProblemHttpResult>> UpdateItem(
        Guid id, Guid itemId, UpdatePlanItemRequestDto request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.UpdateItemAsync(user.RequiredUserId, id, itemId, request.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<PlanItemViewDto>, NotFound, ValidationProblem, ProblemHttpResult>> SetItemPlace(
        Guid id, Guid itemId, SetPlanItemPlaceRequestDto request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.SetItemPlaceAsync(user.RequiredUserId, id, itemId, request.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<PlanItemViewDto>, NotFound, ValidationProblem, ProblemHttpResult>> ClearItemPlace(
        Guid id, Guid itemId, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ClearItemPlaceAsync(user.RequiredUserId, id, itemId, ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound, ValidationProblem, ProblemHttpResult>> UseAsPlace(
        Guid id, Guid itemId, UseAsPlaceRequestDto request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.UseAsPlaceAsync(user.RequiredUserId, id, itemId, request.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<PlanShareLinkDto>, NotFound, ValidationProblem, ProblemHttpResult>> Share(
        Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ShareAsync(user.RequiredUserId, id, ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<NoContent, NotFound>> Unshare(Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.UnshareAsync(user.RequiredUserId, id, ct) == Outcome.Ok ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<SharedPlanDto>, NotFound>> GetShared(string token, PlansManager plans, CancellationToken ct) =>
        await plans.GetSharedAsync(token, ct) is { } shared ? TypedResults.Ok(shared.ToDto()) : TypedResults.NotFound();

    private static async Task<Results<NoContent, NotFound>> RemoveItem(
        Guid id, Guid itemId, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.RemoveItemAsync(user.RequiredUserId, id, itemId, ct) == Outcome.Ok ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound, ValidationProblem, ProblemHttpResult>> Reorder(
        Guid id, ReorderPlanItemsRequestDto request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ReorderAsync(user.RequiredUserId, id, request.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static Results<Ok<TDto>, NotFound, ValidationProblem, ProblemHttpResult> Map<T, TDto>(Result<T> result, Func<T, Ok<TDto>> ok) =>
        result.Outcome switch
        {
            Outcome.Ok => ok(result.Value!),
            Outcome.NotFound => TypedResults.NotFound(),
            Outcome.Invalid => Invalid(result),
            _ => Problem(result),
        };

    private static ValidationProblem Invalid<T>(Result<T> result) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [result.Field!] = [result.Error!] });

    /// <summary>Limit reached → 403 with <c>code: limit_reached</c>; concurrent edit → 409.</summary>
    private static ProblemHttpResult Problem<T>(Result<T> result) => result.Outcome == Outcome.LimitReached
        ? TypedResults.Problem(
            title: "Limit reached", detail: result.Error, statusCode: StatusCodes.Status403Forbidden,
            extensions: new Dictionary<string, object?> { ["code"] = "limit_reached" })
        : TypedResults.Problem(title: result.Error, statusCode: StatusCodes.Status409Conflict);
}
