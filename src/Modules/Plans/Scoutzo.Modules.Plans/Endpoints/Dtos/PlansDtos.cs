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
    string? Notes);

public sealed record CreatePlanRequestDto(
    string? Title,
    string? Occasion,
    string? TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string? Country);

public sealed record PlanDetailsDto(
    PlanSummaryDto Plan,
    string? Notes,
    decimal? BudgetAmount,
    IReadOnlyList<PlanItemViewDto> Items);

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
    string? Notes);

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
    DateTimeOffset UpdatedAt);

public sealed record ReorderPlanItemsRequestDto(
    IReadOnlyList<Guid>? ItemIds);

public sealed record UpdatePlanItemRequestDto(
    string? Title,
    DateTime? StartsAt,
    DateTime? EndsAt,
    decimal? EstimatedCost,
    string? Notes);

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
    string? Status);
