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
    string? PlaceKind = null);

public sealed record CreatePlanRequestDto(
    string? Title,
    string? Occasion,
    string? TimeZone,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string? Country,
    TimeOnly? StartTime = null,
    string? Area = null);

public sealed record PlanDetailsDto(
    PlanSummaryDto Plan,
    string? Notes,
    decimal? BudgetAmount,
    IReadOnlyList<PlanItemViewDto> Items,
    string? ShareToken = null,
    int? TotalMinutes = null,
    string? RouteUrl = null);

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
    PlanStepPlaceDto? Place = null);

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
    Guid? CoverIdeaId = null);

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
    string? Status,
    TimeOnly? StartTime = null,
    TimeOnly? EndTime = null,
    bool? ClearTimes = null,
    string? Area = null,
    IReadOnlyList<string>? Guests = null);

public sealed record SetPlanItemPlaceRequestDto(string? PlaceId, string? Name, string? Kind = null);

public sealed record UseAsPlaceRequestDto(Guid? TargetItemId);

public sealed record PlanShareLinkDto(string Token);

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
    Guid? CoverIdeaId = null);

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
    PlanStepPlaceDto? Place = null);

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
