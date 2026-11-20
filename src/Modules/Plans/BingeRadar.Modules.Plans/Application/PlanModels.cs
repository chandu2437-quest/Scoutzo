using BingeRadar.Modules.Plans.Contracts;

namespace BingeRadar.Modules.Plans.Application;

/// <param name="Title">Defaults to the occasion's name plus "plan", e.g. "Weekend plan".</param>
/// <param name="Occasion">An occasion code, e.g. "weekend".</param>
/// <param name="TimeZone">IANA id, e.g. "Asia/Kolkata". Required: local times are meaningless without it.</param>
/// <param name="Country">Used only to pick a default currency (IN → INR, US → USD).</param>
public sealed record CreatePlanRequest(
    string? Title,
    string? Occasion,
    string? TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string? Country);

/// <summary>Only the fields that are sent change. Use <see cref="ClearDates"/>/<see cref="ClearBudget"/> to remove values.</summary>
/// <param name="Status">draft | scheduled | completed | cancelled. Scheduling needs a date.</param>
/// <param name="TimeZone">Changing it keeps every item's local time and recomputes the instants.</param>
public sealed record UpdatePlanRequest(
    string? Title,
    string? Notes,
    string? TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool? ClearDates,
    decimal? BudgetAmount,
    bool? ClearBudget,
    string? Currency,
    string? Status);

/// <param name="ItemType">experience | title | custom.</param>
/// <param name="ReferenceId">The experience or title id (not for custom items).</param>
/// <param name="Title">Required for custom items; ignored otherwise.</param>
/// <param name="StartsAt">Local time in the plan's time zone, without an offset, e.g. "2026-11-21T19:30:00".</param>
public sealed record AddPlanItemRequest(
    string? ItemType,
    Guid? ReferenceId,
    string? Title,
    DateTime? StartsAt,
    DateTime? EndsAt,
    decimal? EstimatedCost,
    string? Notes);

/// <summary>Replaces the item's editable fields: anything not sent is cleared.</summary>
/// <param name="Title">Custom items only.</param>
public sealed record UpdatePlanItemRequest(
    string? Title,
    DateTime? StartsAt,
    DateTime? EndsAt,
    decimal? EstimatedCost,
    string? Notes);

/// <param name="ItemIds">Every item of the plan, in the new order.</param>
public sealed record ReorderPlanItemsRequest(IReadOnlyList<Guid>? ItemIds);

public sealed record PlanItemPreview(Guid Id, string Title, DateTime? StartsAt);

/// <param name="EstimatedTotal">Sum of the items' estimated costs, when any item has one.</param>
public sealed record PlanSummary(
    Guid Id,
    string Title,
    string? Occasion,
    PlanStatus Status,
    string TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int ItemCount,
    IReadOnlyList<PlanItemPreview> Preview,
    PlanItemPreview? NextItem,
    decimal? EstimatedTotal,
    string? Currency,
    DateTimeOffset UpdatedAt);

/// <param name="Available">False when the idea or title it points at no longer exists (the saved title is shown).</param>
/// <param name="Subtitle">The idea's summary, or a title's year and kind.</param>
/// <param name="StartsAt">Local time in the plan's time zone.</param>
/// <param name="StartsAtUtc">The same moment as an instant.</param>
public sealed record PlanItemView(
    Guid Id,
    int Sequence,
    PlanItemType ItemType,
    Guid? ReferenceId,
    string Title,
    string? Subtitle,
    string? PosterPath,
    bool Available,
    DateTime? StartsAt,
    DateTime? EndsAt,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc,
    decimal? EstimatedCost,
    string? Notes);

public sealed record PlanDetails(
    PlanSummary Plan,
    string? Notes,
    decimal? BudgetAmount,
    IReadOnlyList<PlanItemView> Items);

/// <summary>Which plans to list: upcoming (scheduled, not yet over), drafts, past (done, cancelled or over), or all.</summary>
internal enum PlanView
{
    All,
    Upcoming,
    Drafts,
    Past,
}

internal enum Outcome
{
    Ok,
    NotFound,
    Conflict,
    LimitReached,
    Invalid,
}

internal sealed record Result<T>(Outcome Outcome, T? Value = default, string? Field = null, string? Error = null)
{
    public static Result<T> Ok(T value) => new(Outcome.Ok, value);

    public static Result<T> Fail(Outcome outcome, string field, string error) => new(outcome, default, field, error);
}
