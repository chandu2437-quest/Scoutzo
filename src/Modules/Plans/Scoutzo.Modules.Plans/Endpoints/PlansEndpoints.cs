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

        group.MapPut("/{id:guid}", SaveAll)
            .WithName("Plans_SaveAll")
            .WithSummary("Saves the whole plan (fields and the full itinerary in order) in one transaction. Needs If-Match with the plan's version (ETag): 412 when it changed since, 428 without it.");

        group.MapPost("/{id:guid}/validate", Validate)
            .WithName("Plans_Validate")
            .WithSummary("Read-only check before scheduling: errors (block it), warnings (need acknowledging), ambiguous times (need a choice), known total. With a body (the same shape as PUT), checks those proposed edits without saving them.");

        group.MapPost("/{id:guid}/schedule", Schedule)
            .WithName("Plans_Schedule")
            .WithSummary("Schedules a draft (If-Match with its version): every current warning key acknowledged and every ambiguous time chosen. 422 with the current validation otherwise; 412 when the plan changed; already scheduled → 200 (safe to retry). Not a booking.");

        group.MapGet("/{id:guid}/calendar", Calendar)
            .WithName("Plans_Calendar")
            .WithSummary("The plan as an iCalendar file (text/calendar): one event per timed step (end time or estimated duration; no made-up lengths), or one event for a dated plan without times. 400 when the plan has no date.");

        group.MapGet("/{id:guid}/reminders", GetReminders)
            .WithName("Plans_GetReminders")
            .WithSummary("The owner's reminder choices for the plan (the day before, 2 hours before), when each would go out, and why they can't be turned on yet (blocked: notScheduled | noDate | emailUnconfirmed).");

        group.MapPut("/{id:guid}/reminders", SetReminders)
            .WithName("Plans_SetReminders")
            .WithSummary("Turns reminders on or off (leadMinutes: 1440 and/or 120; empty = off). Turning one on needs a scheduled, dated plan and a confirmed email. Emailed by the Worker.");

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
            .WithSummary("Creates a new read-only share link (earlier links stop working). The token is returned once; expiry 7d, 30d (default) or never.");

        group.MapDelete("/{id:guid}/share", Unshare)
            .WithName("Plans_Unshare")
            .WithSummary("Turns sharing off: every link of the plan stops working.");

        // Anyone with the link (no sign-in): the unguessable token is the permission. Read-only, no personal details.
        endpoints.MapGet("/api/shared/plans/{token}", GetShared)
            .WithTags("Plans")
            .WithName("Plans_GetShared")
            .WithSummary("A shared plan, read-only: title, dates and steps with places. No notes or owner; costs only if the owner chose. 404 for unknown, revoked or expired links.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        endpoints.MapGet("/api/shared/plans/{token}/calendar", SharedCalendar)
            .WithTags("Plans")
            .WithName("Plans_SharedCalendar")
            .WithSummary("A shared plan as an iCalendar file, without notes. 404 for unknown, revoked or expired links and undated plans.")
            .RequireRateLimiting(RateLimitPolicies.Places);

        group.MapPost("/{id:guid}/items/reorder", Reorder)
            .WithName("Plans_ReorderItems")
            .WithSummary("Puts the plan's items in a new order (all items, each once), in one transaction.");

        endpoints.MapRsvpEndpoints();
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

    /// <summary>201 for a new plan; 200 with the same plan when this clientDraftId was created before (safe to retry).</summary>
    private static async Task<Results<Created<PlanDetailsDto>, Ok<PlanDetailsDto>, ValidationProblem, ProblemHttpResult>> Create(
        CreatePlanRequestDto body, ICurrentUser user, PlansManager plans, HttpResponse response, CancellationToken ct)
    {
        var request = body.ToModel();
        var result = await plans.CreateAsync(user.RequiredUserId, request, ct);
        if (result.Outcome == Outcome.Ok)
        {
            var created = result.Value!;
            SetETag(response, created.Plan);
            return created.AlreadyExisted
                ? TypedResults.Ok(created.Plan.ToDto())
                : TypedResults.Created($"/api/plans/{created.Plan.Plan.Id}", created.Plan.ToDto());
        }

        return result.Outcome == Outcome.Invalid
            ? TypedResults.ValidationProblem(new Dictionary<string, string[]> { [result.Field ?? "plan"] = [result.Error ?? "Invalid request."] })
            : TypedResults.Problem(result.Error, statusCode: result.Outcome == Outcome.LimitReached ? StatusCodes.Status403Forbidden : StatusCodes.Status409Conflict);
    }

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound>> Get(Guid id, ICurrentUser user, PlansManager plans, HttpResponse response, CancellationToken ct)
    {
        if (await plans.GetAsync(user.RequiredUserId, id, ct) is not { } plan)
        {
            return TypedResults.NotFound();
        }

        SetETag(response, plan);
        return TypedResults.Ok(plan.ToDto());
    }

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound, ValidationProblem, ProblemHttpResult>> SaveAll(
        Guid id, SavePlanRequestDto body, ICurrentUser user, PlansManager plans, HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        var expected = ParseIfMatch(request.Headers.IfMatch.ToString());
        if (expected is null)
        {
            return TypedResults.Problem("Send If-Match with the plan's version (its ETag).", statusCode: StatusCodes.Status428PreconditionRequired);
        }

        var result = await plans.SaveAllAsync(user.RequiredUserId, id, expected, body.ToModel(), ct);
        switch (result.Outcome)
        {
            case Outcome.Ok:
                SetETag(response, result.Value!);
                return TypedResults.Ok(result.Value!.ToDto());
            case Outcome.NotFound:
                return TypedResults.NotFound();
            case Outcome.Invalid:
                return TypedResults.ValidationProblem(new Dictionary<string, string[]> { [result.Field ?? "plan"] = [result.Error ?? "Invalid request."] });
            case Outcome.Conflict:
                return TypedResults.Problem(result.Error, statusCode: StatusCodes.Status412PreconditionFailed);
            default:
                return TypedResults.Problem(result.Error, statusCode: StatusCodes.Status403Forbidden);
        }
    }

    private static async Task<Results<Ok<PlanValidationDto>, NotFound, ValidationProblem, ProblemHttpResult>> Validate(
        Guid id, SavePlanRequestDto? body, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ValidateAsync(user.RequiredUserId, id, body?.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<PlanDetailsDto>, UnprocessableEntity<PlanValidationDto>, NotFound, ValidationProblem, ProblemHttpResult>> Schedule(
        Guid id, SchedulePlanRequestDto? body, ICurrentUser user, PlansManager plans, HttpRequest request, HttpResponse response, CancellationToken ct)
    {
        var expected = ParseIfMatch(request.Headers.IfMatch.ToString());
        if (expected is null)
        {
            return TypedResults.Problem("Send If-Match with the plan's version (its ETag).", statusCode: StatusCodes.Status428PreconditionRequired);
        }

        var result = await plans.ScheduleAsync(user.RequiredUserId, id, expected, body?.ToModel() ?? new SchedulePlanRequest(), ct);
        switch (result.Outcome)
        {
            case Outcome.Ok when result.Value!.Plan is { } plan:
                SetETag(response, plan);
                return TypedResults.Ok(plan.ToDto());
            case Outcome.Ok:
                return TypedResults.UnprocessableEntity(result.Value!.Validation!.ToDto());
            case Outcome.NotFound:
                return TypedResults.NotFound();
            case Outcome.Invalid:
                return Invalid(result);
            case Outcome.Conflict:
                return TypedResults.Problem(result.Error, statusCode: StatusCodes.Status412PreconditionFailed);
            default:
                return Problem(result);
        }
    }

    private static async Task<Results<ContentHttpResult, NotFound, ValidationProblem>> Calendar(
        Guid id, ICurrentUser user, PlansManager plans, HttpResponse response, CancellationToken ct)
    {
        var result = await plans.CalendarAsync(user.RequiredUserId, id, ct);
        return result.Outcome switch
        {
            Outcome.Ok => CalendarFile(response, result.Value!),
            Outcome.NotFound => TypedResults.NotFound(),
            _ => Invalid(result),
        };
    }

    private static async Task<Results<ContentHttpResult, NotFound>> SharedCalendar(string token, PlansManager plans, HttpResponse response, CancellationToken ct)
    {
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        return await plans.SharedCalendarAsync(token, ct) is { } file ? CalendarFile(response, file) : TypedResults.NotFound();
    }

    private static ContentHttpResult CalendarFile(HttpResponse response, PlanCalendarFile file)
    {
        response.Headers.CacheControl = "private, no-store";
        response.Headers.ContentDisposition = $"attachment; filename=\"{file.FileName}\"";
        return TypedResults.Text(file.Content, "text/calendar; charset=utf-8");
    }

    private static async Task<Results<Ok<PlanRemindersDto>, NotFound>> GetReminders(Guid id, ICurrentUser user, RemindersManager reminders, CancellationToken ct) =>
        await reminders.GetAsync(user.RequiredUserId, id, ct) is { } view ? TypedResults.Ok(view.ToDto()) : TypedResults.NotFound();

    private static async Task<Results<Ok<PlanRemindersDto>, NotFound, ValidationProblem, ProblemHttpResult>> SetReminders(
        Guid id, SetPlanRemindersRequestDto body, ICurrentUser user, RemindersManager reminders, CancellationToken ct) =>
        Map(await reminders.SetAsync(user.RequiredUserId, id, body.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static void SetETag(HttpResponse response, PlanDetails plan)
    {
        if (plan.Version is { } version)
        {
            response.Headers.ETag = $"\"{version}\"";
        }
    }

    /// <summary>The version from an If-Match header ("…" or W/"…"); null when missing or not a version.</summary>
    private static byte[]? ParseIfMatch(string header)
    {
        var value = header.Trim();
        if (value.StartsWith("W/", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        value = value.Trim('"');
        if (value.Length is 0 or > 64)
        {
            return null;
        }

        var bytes = new byte[48];
        return Convert.TryFromBase64String(value, bytes, out var written) && written > 0 ? bytes[..written] : null;
    }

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
        Guid id, SharePlanRequestDto? body, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ShareAsync(user.RequiredUserId, id, body?.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<NoContent, NotFound>> Unshare(Guid id, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.UnshareAsync(user.RequiredUserId, id, ct) == Outcome.Ok ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<SharedPlanDto>, NotFound>> GetShared(string token, PlansManager plans, HttpResponse response, CancellationToken ct)
    {
        // Never cached or indexed: revoking must take effect on the next request.
        response.Headers.CacheControl = "private, no-store";
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        return await plans.GetSharedAsync(token, ct) is { } shared ? TypedResults.Ok(shared.ToDto()) : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound>> RemoveItem(
        Guid id, Guid itemId, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        await plans.RemoveItemAsync(user.RequiredUserId, id, itemId, ct) == Outcome.Ok ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<Results<Ok<PlanDetailsDto>, NotFound, ValidationProblem, ProblemHttpResult>> Reorder(
        Guid id, ReorderPlanItemsRequestDto request, ICurrentUser user, PlansManager plans, CancellationToken ct) =>
        Map(await plans.ReorderAsync(user.RequiredUserId, id, request.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    internal static Results<Ok<TDto>, NotFound, ValidationProblem, ProblemHttpResult> Map<T, TDto>(Result<T> result, Func<T, Ok<TDto>> ok) =>
        result.Outcome switch
        {
            Outcome.Ok => ok(result.Value!),
            Outcome.NotFound => TypedResults.NotFound(),
            Outcome.Invalid => Invalid(result),
            _ => Problem(result),
        };

    internal static ValidationProblem Invalid<T>(Result<T> result) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [result.Field!] = [result.Error!] });

    /// <summary>Limit reached → 403 with <c>code: limit_reached</c>; concurrent edit → 409.</summary>
    internal static ProblemHttpResult Problem<T>(Result<T> result) => result.Outcome == Outcome.LimitReached
        ? TypedResults.Problem(
            title: "Limit reached", detail: result.Error, statusCode: StatusCodes.Status403Forbidden,
            extensions: new Dictionary<string, object?> { ["code"] = "limit_reached" })
        : TypedResults.Problem(title: result.Error, statusCode: StatusCodes.Status409Conflict);
}
