using Scoutzo.Modules.Plans.Contracts;

namespace Scoutzo.Modules.Plans.Endpoints.Dtos;

// The Plans API's request and response shapes. Business objects never reach the API: the endpoints map
// to and from these (Endpoints/Mappings). Names end in "Dto"; the OpenAPI document drops the suffix.

public sealed record AddPlanItemRequestDto(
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

public sealed record CreatePlanRequestDto(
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
    IReadOnlyList<SavePlanItemDto>? Items = null,
    decimal? BudgetAmount = null,
    TimeOnly? EndTime = null,
    string? Notes = null,
    string? Status = null);

public sealed record SavePlanRequestDto(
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
    IReadOnlyList<SavePlanItemDto>? Items);

public sealed record SavePlanItemDto(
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

public sealed record PlanDetailsDto(
    PlanSummaryDto Plan,
    string? Notes,
    decimal? BudgetAmount,
    IReadOnlyList<PlanItemViewDto> Items,
    PlanSharingDto? Sharing = null,
    int? TotalMinutes = null,
    string? RouteUrl = null,
    string? Version = null,
    PlanValidationDto? Validation = null);

public sealed record PlanIssueDto(string Code, string Key, string Message, string? Field = null, Guid? ItemId = null);

public sealed record AmbiguousPlanTimeDto(Guid ItemId, string Field, string ItemTitle, DateTime Local, int EarlierOffsetMinutes, int LaterOffsetMinutes, string Chosen);

public sealed record PlanValidationDto(
    bool Ready,
    IReadOnlyList<PlanIssueDto> Errors,
    IReadOnlyList<PlanIssueDto> Warnings,
    IReadOnlyList<AmbiguousPlanTimeDto> AmbiguousTimes,
    decimal? KnownTotal,
    int UnknownCostCount);

public sealed record PlanTimeChoiceDto(Guid ItemId, string Field, string Choice);

public sealed record SchedulePlanRequestDto(IReadOnlyList<string>? AcknowledgedWarnings = null, IReadOnlyList<PlanTimeChoiceDto>? TimeChoices = null);

public sealed record PlanItemPreviewDto(
    Guid Id,
    string Title,
    DateTime? StartsAt);

public sealed record PlanItemViewDto(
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
    PlanStepPlaceDto? Place = null,
    string StepKind = "custom",
    string CostBasis = "group",
    int? Quantity = null,
    int? DurationMinutes = null,
    decimal? GroupCost = null,
    PlanStepCheckDto? Check = null);

/// <summary>What changed at a step's place since it was planned (closedPermanently | closedTemporarily | closedAtTime), from live provider facts.</summary>
public sealed record PlanStepCheckDto(string Kind, string Message);

public sealed record PlanSummaryDto(
    Guid Id,
    string Title,
    string? Occasion,
    PlanStatus Status,
    string TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int ItemCount,
    IReadOnlyList<PlanItemPreviewDto> Preview,
    PlanItemPreviewDto? NextItem,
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

public sealed record ReorderPlanItemsRequestDto(
    IReadOnlyList<Guid>? ItemIds);

public sealed record UpdatePlanItemRequestDto(
    string? Title,
    DateTime? StartsAt,
    DateTime? EndsAt,
    decimal? EstimatedCost,
    string? Notes, string? CostBasis = null, int? Quantity = null, int? DurationMinutes = null);

public sealed record UpdatePlanRequestDto(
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

public sealed record SetPlanItemPlaceRequestDto(string? PlaceId, string? Name, string? Kind = null);

public sealed record UseAsPlaceRequestDto(Guid? TargetItemId);

public sealed record PlanShareLinkDto(string Token, DateTimeOffset? ExpiresAt, bool ShowCosts);

public sealed record SharePlanRequestDto(string? Expiry, bool? ShowCosts);

public sealed record PlanSharingDto(DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt, bool ShowCosts);

public sealed record SharedPlanDto(
    string Title,
    string? Occasion,
    string TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    IReadOnlyList<SharedPlanItemDto> Items,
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

public sealed record SharedPlanItemDto(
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
    PlanStepPlaceDto? Place = null,
    string StepKind = "custom",
    decimal? EstimatedCost = null,
    int? DurationMinutes = null);

public sealed record PlanPlaceFactsDto(
    string? Category,
    double? Rating,
    int? RatingCount,
    int? PriceLevel,
    double? Latitude,
    double? Longitude,
    string? Address,
    bool? OpenNow,
    string? PhotoName,
    string? WebsiteUrl = null);

public sealed record PlanStepPlaceDto(
    string Name,
    string? Kind,
    string? PlaceId,
    string MapUrl,
    string DirectionsUrl,
    PlanPlaceFactsDto? Facts,
    int? DistanceFromPreviousMeters);

public sealed record PlanReminderOptionDto(int LeadMinutes, string Label, DateTime? SendsAtLocal, DateTimeOffset? SendsAtUtc, bool On, DateTimeOffset? SentAt);

public sealed record PlanRemindersDto(string? Email, bool EmailConfirmed, string? Blocked, IReadOnlyList<PlanReminderOptionDto> Options);

public sealed record SetPlanRemindersRequestDto(IReadOnlyList<int>? LeadMinutes);
