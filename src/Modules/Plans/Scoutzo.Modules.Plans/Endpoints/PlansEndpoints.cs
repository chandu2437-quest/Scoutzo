using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Managers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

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

        group.MapPost("/{id:guid}/items/reorder", Reorder)
            .WithName("Plans_ReorderItems")
            .WithSummary("Puts the plan's items in a new order (all items, each once), in one transaction.");

        return endpoints;
    }

    private static async Task<Results<Ok<IReadOnlyList<PlanSummary>>, ValidationProblem>> List(
        ICurrentUser user, PlansManager plans, CancellationToken ct, string? view = null)
    {
        var errors = new Dictionary<string, string[]>();
        var parsed = QueryValues.ParseEnum<PlanView>(view, "view", errors, PlanView.All);
        return errors.Count > 0
            ? TypedResults.ValidationProblem(errors)
            : TypedResults.Ok(await plans.ListAsync(user.RequiredUserId, parsed!.Value, ct));
    }

    private static async Task<Results<Created<PlanDetails>, ValidationProblem, ProblemHttpResult>> Create(
        CreatePlanRequest request, ICurrentUser user, PlansManager plans, CancellationToken ct)
    {
        var result = await plans.CreateAsync(user.RequiredUserId, request, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Created($"/api/plans/{result.Value!.Plan.Id}", result.Value),
            Outcome.Invalid => Invalid(result),
            _ => Problem(result),
        };
    }

    private static async Task<Results<Ok<PlanDetails>, NotFound>> Get(Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.GetAsync(user.RequiredUserId, id, ct) is { } plan ? TypedResults.Ok(plan) : TypedResults.NotFound();

    private static async Task<Results<Ok<PlanDetails>, NotFound, ValidationProblem, ProblemHttpResult>> Update(
        Guid id, UpdatePlanRequest request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.UpdateAsync(user.RequiredUserId, id, request, ct), v => TypedResults.Ok(v));

    private static async Task<Results<NoContent, NotFound>> Delete(Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.DeleteAsync(user.RequiredUserId, id, ct) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Created<PlanItemView>, NotFound, ValidationProblem, ProblemHttpResult>> AddItem(
        Guid id, AddPlanItemRequest request, ICurrentUser user, PlansManager plans, CancellationToken ct)
    {
        var result = await plans.AddItemAsync(user.RequiredUserId, id, request, ct);
        return result.Outcome switch
        {
            Outcome.Ok => TypedResults.Created($"/api/plans/{id}", result.Value),
            Outcome.NotFound => TypedResults.NotFound(),
            Outcome.Invalid => Invalid(result),
            _ => Problem(result),
        };
    }

    private static async Task<Results<Ok<PlanItemView>, NotFound, ValidationProblem, ProblemHttpResult>> UpdateItem(
        Guid id, Guid itemId, UpdatePlanItemRequest request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.UpdateItemAsync(user.RequiredUserId, id, itemId, request, ct), v => TypedResults.Ok(v));

    private static async Task<Results<NoContent, NotFound>> RemoveItem(
        Guid id, Guid itemId, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.RemoveItemAsync(user.RequiredUserId, id, itemId, ct) == Outcome.Ok ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<PlanDetails>, NotFound, ValidationProblem, ProblemHttpResult>> Reorder(
        Guid id, ReorderPlanItemsRequest request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ReorderAsync(user.RequiredUserId, id, request, ct), v => TypedResults.Ok(v));

    private static Results<Ok<T>, NotFound, ValidationProblem, ProblemHttpResult> Map<T>(Result<T> result, Func<T, Ok<T>> ok) =>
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
