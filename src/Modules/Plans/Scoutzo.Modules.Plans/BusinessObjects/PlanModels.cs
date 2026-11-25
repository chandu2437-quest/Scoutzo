using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Plans.Contracts;

namespace Scoutzo.Modules.Plans.BusinessObjects;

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
    string? Country,
    TimeOnly? StartTime = null,
    string? Area = null,
    int? PartySize = null,
    Guid? ClientDraftId = null,
    IReadOnlyList<SavePlanItem>? Items = null,
    decimal? BudgetAmount = null,
    TimeOnly? EndTime = null,
    string? Notes = null,
    string? Status = null);

/// <summary>
/// The whole editable plan, saved at once (Plan Builder). Fields replace what's there; guests, sharing and the time zone are
/// managed separately. Items are the full itinerary in order: an item with a known <c>Id</c> keeps it, one without is new, and
/// items left out are removed.
/// </summary>
/// <param name="Status">draft | scheduled, or null to keep the current status.</param>
public sealed record SavePlanRequest(
    string? Title,
    DateOnly? StartDate,
    DateOnly? EndDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? Area,
    int? PartySize,
    decimal? BudgetAmount,
    string? Notes,
    string? Status,
    IReadOnlyList<SavePlanItem>? Items);

/// <summary>One step in a saved itinerary.</summary>
/// <param name="StepKind">restaurant | activity | movie | idea | custom.</param>
/// <param name="ItemType">experience | title | custom.</param>
public sealed record SavePlanItem(
    Guid? Id,
    string? StepKind,
    string? ItemType,
    Guid? ReferenceId,
    string? Title,
    DateTime? StartsAt,
    DateTime? EndsAt,
    decimal? EstimatedCost,
    string? Notes,
    string? PlaceId,
    string? PlaceName,
    string? PlaceKind, string? CostBasis = null, int? Quantity = null, int? DurationMinutes = null);

/// <summary>A created plan; <c>AlreadyExisted</c> when the same client draft had been created before.</summary>
public sealed record CreatedPlan(PlanDetails Plan, bool AlreadyExisted);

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
    string? Status,
    TimeOnly? StartTime = null,
    TimeOnly? EndTime = null,
    bool? ClearTimes = null,
    string? Area = null,
    IReadOnlyList<string>? Guests = null,
    int? PartySize = null);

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
    string? Notes,
    string? PlaceId = null,
    string? PlaceName = null,
    string? PlaceKind = null,
    string? StepKind = null);

/// <summary>Where a step happens.</summary>
/// <param name="PlaceId">The places provider's id (e.g. a Google place id); optional when picking by name only.</param>
/// <param name="Name">The place's name, shown on the step (1–120 characters).</param>
/// <param name="Kind">restaurant | activity | getaway (our own label, optional).</param>
public sealed record SetPlanItemPlaceRequest(string? PlaceId, string? Name, string? Kind = null);

/// <summary>
/// Live facts for a step's place, fetched from the places provider for this view only (never stored): what it is, rating,
/// price level, location for distances and directions, and whether it's open now.
/// </summary>
public sealed record PlanPlaceFacts(
    string? Category,
    double? Rating,
    int? RatingCount,
    int? PriceLevel,
    double? Latitude,
    double? Longitude,
    string? Address,
    bool? OpenNow,
    string? PhotoName,
    string? WebsiteUrl = null,
    IReadOnlyList<OpeningPeriod>? Periods = null,
    IReadOnlyList<string>? WeekdayHours = null,
    PlaceBusinessStatus BusinessStatus = PlaceBusinessStatus.Unknown);

/// <summary>
/// Something about a saved step that changed since it was planned, from the provider's live facts (owner's view and reminder
/// emails only). Kind is one of the constants; Message is ready to show.
/// </summary>
public sealed record PlanStepCheck(string Kind, string Message)
{
    public const string ClosedPermanently = "closedPermanently";
    public const string ClosedTemporarily = "closedTemporarily";
    public const string ClosedAtTime = "closedAtTime";
}

/// <summary>A step's place in a plan view: our label, and live facts when the provider has them.</summary>
/// <param name="DirectionsUrl">Turn-by-turn directions to the place (from wherever the viewer is).</param>
/// <param name="DistanceFromPreviousMeters">Straight-line distance from the previous step's place, when both are known.</param>
public sealed record PlanStepPlace(
    string Name,
    string? Kind,
    string? PlaceId,
    string MapUrl,
    string DirectionsUrl,
    PlanPlaceFacts? Facts,
    int? DistanceFromPreviousMeters);

/// <summary>Moves a step that names a place onto another step as its place, then removes it.</summary>
public sealed record UseAsPlaceRequest(Guid? TargetItemId);

/// <summary>The read-only link for sharing a plan, e.g. "/p/abc…" (the web adds its own origin).</summary>
/// <param name="Token">Shown once: only its hash is stored.</param>
public sealed record PlanShareLink(string Token, DateTimeOffset? ExpiresAt, bool ShowCosts);

/// <summary>Creating a share link.</summary>
/// <param name="Expiry">7d | 30d (default) | never.</param>
/// <param name="ShowCosts">Show estimated costs and the budget to friends (default no).</param>
public sealed record SharePlanRequest(string? Expiry, bool? ShowCosts);

/// <summary>The plan's working share link, without its token (the owner keeps the link they were given).</summary>
public sealed record PlanSharing(DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt, bool ShowCosts);

/// <summary>A stored share link (its token's hash only).</summary>
internal sealed record PlanShareRecord(Guid Id, Guid PlanId, byte[] TokenHash, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt, DateTimeOffset? RevokedAt, bool ShowCosts);

/// <summary>A plan as friends see it through a share link: no notes, costs, budget or owner details.</summary>
public sealed record SharedPlan(
    string Title,
    string? Occasion,
    string TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    IReadOnlyList<SharedPlanItem> Items,
    int? TotalMinutes = null,
    string? RouteUrl = null,
    TimeOnly? StartTime = null,
    TimeOnly? EndTime = null,
    string? Area = null,
    IReadOnlyList<string>? Guests = null,
    Guid? CoverIdeaId = null,
    int PartySize = 1,
    DateTimeOffset? UpdatedAt = null,
    DateTimeOffset? ExpiresAt = null,
    decimal? BudgetAmount = null,
    string? Currency = null,
    int Going = 0,
    int Maybe = 0);

public sealed record SharedPlanItem(
    PlanItemType ItemType,
    Guid? ReferenceId,
    string Title,
    string? Subtitle,
    string? PosterPath,
    DateTime? StartsAt,
    DateTime? EndsAt,
    DateTimeOffset? StartsAtUtc,
    DateTimeOffset? EndsAtUtc,
    string? PlaceName,
    string? PlaceUrl,
    PlanStepPlace? Place = null,
    string StepKind = "custom",
    decimal? EstimatedCost = null,
    int? DurationMinutes = null);

/// <summary>Replaces the item's editable fields: anything not sent is cleared.</summary>
/// <param name="Title">Custom items only.</param>
public sealed record UpdatePlanItemRequest(
    string? Title,
    DateTime? StartsAt,
    DateTime? EndsAt,
    decimal? EstimatedCost,
    string? Notes, string? CostBasis = null, int? Quantity = null, int? DurationMinutes = null);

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
    DateTimeOffset UpdatedAt,
    TimeOnly? StartTime = null,
    TimeOnly? EndTime = null,
    string? Area = null,
    IReadOnlyList<string>? Guests = null,
    IReadOnlyList<string>? PlaceNames = null,
    Guid? CoverIdeaId = null,
    int PartySize = 1);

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
    string? Notes,
    string? PlaceId = null,
    string? PlaceName = null,
    string? PlaceUrl = null,
    PlanStepPlace? Place = null,
    string StepKind = "custom",
    string CostBasis = "group",
    int? Quantity = null,
    int? DurationMinutes = null,
    decimal? GroupCost = null,
    PlanStepCheck? Check = null);

/// <param name="Sharing">Set while the plan has a working share link.</param>
public sealed record PlanDetails(
    PlanSummary Plan,
    string? Notes,
    decimal? BudgetAmount,
    IReadOnlyList<PlanItemView> Items,
    PlanSharing? Sharing = null,
    int? TotalMinutes = null,
    string? RouteUrl = null,
    string? Version = null,
    PlanValidation? Validation = null);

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
