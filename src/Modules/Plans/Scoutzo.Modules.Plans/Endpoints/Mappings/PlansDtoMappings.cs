using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;
using Scoutzo.Modules.Plans.Endpoints.Dtos;

namespace Scoutzo.Modules.Plans.Endpoints.Mappings;

/// <summary>Explicit, compiler-checked mappings between the Plans business objects and API DTOs.</summary>
internal static class PlansDtoMappings
{
    public static AddPlanItemRequestDto ToDto(this AddPlanItemRequest x) => new(
        x.ItemType,
        x.ReferenceId,
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes);

    public static AddPlanItemRequest ToModel(this AddPlanItemRequestDto x) => new(
        x.ItemType,
        x.ReferenceId,
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes);

    public static CreatePlanRequestDto ToDto(this CreatePlanRequest x) => new(
        x.Title,
        x.Occasion,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.Country);

    public static CreatePlanRequest ToModel(this CreatePlanRequestDto x) => new(
        x.Title,
        x.Occasion,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.Country);

    public static PlanDetailsDto ToDto(this PlanDetails x) => new(
        x.Plan.ToDto(),
        x.Notes,
        x.BudgetAmount,
        [.. x.Items.Select(i => i.ToDto())]);

    public static PlanDetails ToModel(this PlanDetailsDto x) => new(
        x.Plan.ToModel(),
        x.Notes,
        x.BudgetAmount,
        [.. x.Items.Select(i => i.ToModel())]);

    public static PlanItemPreviewDto ToDto(this PlanItemPreview x) => new(
        x.Id,
        x.Title,
        x.StartsAt);

    public static PlanItemPreview ToModel(this PlanItemPreviewDto x) => new(
        x.Id,
        x.Title,
        x.StartsAt);

    public static PlanItemViewDto ToDto(this PlanItemView x) => new(
        x.Id,
        x.Sequence,
        x.ItemType,
        x.ReferenceId,
        x.Title,
        x.Subtitle,
        x.PosterPath,
        x.Available,
        x.StartsAt,
        x.EndsAt,
        x.StartsAtUtc,
        x.EndsAtUtc,
        x.EstimatedCost,
        x.Notes);

    public static PlanItemView ToModel(this PlanItemViewDto x) => new(
        x.Id,
        x.Sequence,
        x.ItemType,
        x.ReferenceId,
        x.Title,
        x.Subtitle,
        x.PosterPath,
        x.Available,
        x.StartsAt,
        x.EndsAt,
        x.StartsAtUtc,
        x.EndsAtUtc,
        x.EstimatedCost,
        x.Notes);

    public static PlanSummaryDto ToDto(this PlanSummary x) => new(
        x.Id,
        x.Title,
        x.Occasion,
        x.Status,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.ItemCount,
        [.. x.Preview.Select(i => i.ToDto())],
        x.NextItem?.ToDto(),
        x.EstimatedTotal,
        x.Currency,
        x.UpdatedAt);

    public static PlanSummary ToModel(this PlanSummaryDto x) => new(
        x.Id,
        x.Title,
        x.Occasion,
        x.Status,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.ItemCount,
        [.. x.Preview.Select(i => i.ToModel())],
        x.NextItem?.ToModel(),
        x.EstimatedTotal,
        x.Currency,
        x.UpdatedAt);

    public static ReorderPlanItemsRequestDto ToDto(this ReorderPlanItemsRequest x) => new(
        x.ItemIds);

    public static ReorderPlanItemsRequest ToModel(this ReorderPlanItemsRequestDto x) => new(
        x.ItemIds);

    public static UpdatePlanItemRequestDto ToDto(this UpdatePlanItemRequest x) => new(
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes);

    public static UpdatePlanItemRequest ToModel(this UpdatePlanItemRequestDto x) => new(
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes);

    public static UpdatePlanRequestDto ToDto(this UpdatePlanRequest x) => new(
        x.Title,
        x.Notes,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.ClearDates,
        x.BudgetAmount,
        x.ClearBudget,
        x.Currency,
        x.Status);

    public static UpdatePlanRequest ToModel(this UpdatePlanRequestDto x) => new(
        x.Title,
        x.Notes,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.ClearDates,
        x.BudgetAmount,
        x.ClearBudget,
        x.Currency,
        x.Status);
}
