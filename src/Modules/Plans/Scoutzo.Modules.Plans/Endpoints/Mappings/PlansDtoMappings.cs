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
        x.Notes,
        x.PlaceId,
        x.PlaceName,
        x.PlaceKind,
        x.StepKind);

    public static AddPlanItemRequest ToModel(this AddPlanItemRequestDto x) => new(
        x.ItemType,
        x.ReferenceId,
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes,
        x.PlaceId,
        x.PlaceName,
        x.PlaceKind,
        x.StepKind);

    public static CreatePlanRequestDto ToDto(this CreatePlanRequest x) => new(
        x.Title,
        x.Occasion,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.Country,
        x.StartTime,
        x.Area,
        x.PartySize,
        x.ClientDraftId,
        x.Items is null ? null : [.. x.Items.Select(i => i.ToModelOrDto())],
        x.BudgetAmount,
        x.EndTime,
        x.Notes,
        x.Status);

    public static CreatePlanRequest ToModel(this CreatePlanRequestDto x) => new(
        x.Title,
        x.Occasion,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        x.Country,
        x.StartTime,
        x.Area,
        x.PartySize,
        x.ClientDraftId,
        x.Items is null ? null : [.. x.Items.Select(i => i.ToModelOrDto())],
        x.BudgetAmount,
        x.EndTime,
        x.Notes,
        x.Status);

    public static PlanDetailsDto ToDto(this PlanDetails x) => new(
        x.Plan.ToDto(),
        x.Notes,
        x.BudgetAmount,
        [.. x.Items.Select(i => i.ToDto())],
        x.Sharing?.ToDto(),
        x.TotalMinutes,
        x.RouteUrl,
        x.Version,
        x.Validation?.ToDto());

    public static PlanDetails ToModel(this PlanDetailsDto x) => new(
        x.Plan.ToModel(),
        x.Notes,
        x.BudgetAmount,
        [.. x.Items.Select(i => i.ToModel())],
        x.Sharing?.ToModel(),
        x.TotalMinutes,
        x.RouteUrl,
        x.Version,
        x.Validation?.ToModel());

    public static PlanIssueDto ToDto(this PlanIssue x) => new(x.Code, x.Key, x.Message, x.Field, x.ItemId);

    public static PlanIssue ToModel(this PlanIssueDto x) => new(x.Code, x.Key, x.Message, x.Field, x.ItemId);

    public static AmbiguousPlanTimeDto ToDto(this AmbiguousPlanTime x) =>
        new(x.ItemId, x.Field, x.ItemTitle, x.Local, x.EarlierOffsetMinutes, x.LaterOffsetMinutes, x.Chosen);

    public static AmbiguousPlanTime ToModel(this AmbiguousPlanTimeDto x) =>
        new(x.ItemId, x.Field, x.ItemTitle, x.Local, x.EarlierOffsetMinutes, x.LaterOffsetMinutes, x.Chosen);

    public static PlanValidationDto ToDto(this PlanValidation x) => new(
        x.Ready, [.. x.Errors.Select(e => e.ToDto())], [.. x.Warnings.Select(w => w.ToDto())], [.. x.AmbiguousTimes.Select(a => a.ToDto())],
        x.KnownTotal, x.UnknownCostCount);

    public static PlanValidation ToModel(this PlanValidationDto x) => new(
        x.Ready, [.. x.Errors.Select(e => e.ToModel())], [.. x.Warnings.Select(w => w.ToModel())], [.. x.AmbiguousTimes.Select(a => a.ToModel())],
        x.KnownTotal, x.UnknownCostCount);

    public static SchedulePlanRequest ToModel(this SchedulePlanRequestDto x) =>
        new(x.AcknowledgedWarnings, x.TimeChoices is null ? null : [.. x.TimeChoices.Select(c => new PlanTimeChoice(c.ItemId, c.Field, c.Choice))]);

    public static SchedulePlanRequestDto ToDto(this SchedulePlanRequest x) =>
        new(x.AcknowledgedWarnings, x.TimeChoices is null ? null : [.. x.TimeChoices.Select(c => new PlanTimeChoiceDto(c.ItemId, c.Field, c.Choice))]);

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
        x.Notes,
        x.PlaceId,
        x.PlaceName,
        x.PlaceUrl,
        x.Place?.ToDto(),
        x.StepKind,
        x.CostBasis,
        x.Quantity,
        x.DurationMinutes,
        x.GroupCost,
        x.Check is { } c ? new PlanStepCheckDto(c.Kind, c.Message) : null);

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
        x.Notes,
        x.PlaceId,
        x.PlaceName,
        x.PlaceUrl,
        x.Place?.ToModel(),
        x.StepKind,
        x.CostBasis,
        x.Quantity,
        x.DurationMinutes,
        x.GroupCost,
        x.Check is { } c ? new PlanStepCheck(c.Kind, c.Message) : null);

    public static SavePlanRequest ToModel(this SavePlanRequestDto x) => new(
        x.Title, x.StartDate, x.EndDate, x.StartTime, x.EndTime, x.Area, x.PartySize, x.BudgetAmount, x.Notes, x.Status,
        x.Items is null ? null : [.. x.Items.Select(i => i.ToModelOrDto())]);

    public static SavePlanRequestDto ToDto(this SavePlanRequest x) => new(
        x.Title, x.StartDate, x.EndDate, x.StartTime, x.EndTime, x.Area, x.PartySize, x.BudgetAmount, x.Notes, x.Status,
        x.Items is null ? null : [.. x.Items.Select(i => i.ToModelOrDto())]);

    private static SavePlanItem ToModelOrDto(this SavePlanItemDto x) => new(
        x.Id, x.StepKind, x.ItemType, x.ReferenceId, x.Title, x.StartsAt, x.EndsAt, x.EstimatedCost, x.Notes, x.PlaceId, x.PlaceName, x.PlaceKind,
        x.CostBasis, x.Quantity, x.DurationMinutes);

    private static SavePlanItemDto ToModelOrDto(this SavePlanItem x) => new(
        x.Id, x.StepKind, x.ItemType, x.ReferenceId, x.Title, x.StartsAt, x.EndsAt, x.EstimatedCost, x.Notes, x.PlaceId, x.PlaceName, x.PlaceKind,
        x.CostBasis, x.Quantity, x.DurationMinutes);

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
        x.UpdatedAt,
        x.StartTime,
        x.EndTime,
        x.Area,
        x.Guests,
        x.PlaceNames,
        x.CoverIdeaId,
        x.PartySize);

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
        x.UpdatedAt,
        x.StartTime,
        x.EndTime,
        x.Area,
        x.Guests,
        x.PlaceNames,
        x.CoverIdeaId,
        x.PartySize);

    public static ReorderPlanItemsRequestDto ToDto(this ReorderPlanItemsRequest x) => new(
        x.ItemIds);

    public static ReorderPlanItemsRequest ToModel(this ReorderPlanItemsRequestDto x) => new(
        x.ItemIds);

    public static UpdatePlanItemRequestDto ToDto(this UpdatePlanItemRequest x) => new(
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes,
        x.CostBasis,
        x.Quantity,
        x.DurationMinutes);

    public static UpdatePlanItemRequest ToModel(this UpdatePlanItemRequestDto x) => new(
        x.Title,
        x.StartsAt,
        x.EndsAt,
        x.EstimatedCost,
        x.Notes,
        x.CostBasis,
        x.Quantity,
        x.DurationMinutes);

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
        x.Status,
        x.StartTime,
        x.EndTime,
        x.ClearTimes,
        x.Area,
        x.Guests,
        x.PartySize);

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
        x.Status,
        x.StartTime,
        x.EndTime,
        x.ClearTimes,
        x.Area,
        x.Guests,
        x.PartySize);

    public static SetPlanItemPlaceRequest ToModel(this SetPlanItemPlaceRequestDto x) => new(x.PlaceId, x.Name, x.Kind);

    public static UseAsPlaceRequest ToModel(this UseAsPlaceRequestDto x) => new(x.TargetItemId);

    public static PlanShareLinkDto ToDto(this PlanShareLink x) => new(x.Token, x.ExpiresAt, x.ShowCosts);

    public static SharePlanRequest ToModel(this SharePlanRequestDto x) => new(x.Expiry, x.ShowCosts);

    public static PlanSharingDto ToDto(this PlanSharing x) => new(x.CreatedAt, x.ExpiresAt, x.ShowCosts);

    public static PlanSharing ToModel(this PlanSharingDto x) => new(x.CreatedAt, x.ExpiresAt, x.ShowCosts);

    public static SharedPlanDto ToDto(this SharedPlan x) => new(
        x.Title,
        x.Occasion,
        x.TimeZone,
        x.StartDate,
        x.EndDate,
        [.. x.Items.Select(i => i.ToDto())],
        x.TotalMinutes,
        x.RouteUrl,
        x.StartTime,
        x.EndTime,
        x.Area,
        x.Guests,
        x.CoverIdeaId,
        x.PartySize,
        x.UpdatedAt,
        x.ExpiresAt,
        x.BudgetAmount,
        x.Currency,
        x.Going,
        x.Maybe);

    public static SharedPlanItemDto ToDto(this SharedPlanItem x) => new(
        x.ItemType,
        x.ReferenceId,
        x.Title,
        x.Subtitle,
        x.PosterPath,
        x.StartsAt,
        x.EndsAt,
        x.StartsAtUtc,
        x.EndsAtUtc,
        x.PlaceName,
        x.PlaceUrl,
        x.Place?.ToDto(),
        x.StepKind,
        x.EstimatedCost,
        x.DurationMinutes);

    public static PlanStepPlaceDto ToDto(this PlanStepPlace x) => new(
        x.Name,
        x.Kind,
        x.PlaceId,
        x.MapUrl,
        x.DirectionsUrl,
        x.Facts is { } f ? new PlanPlaceFactsDto(f.Category, f.Rating, f.RatingCount, f.PriceLevel, f.Latitude, f.Longitude, f.Address, f.OpenNow, f.PhotoName, f.WebsiteUrl) : null,
        x.DistanceFromPreviousMeters);

    public static PlanStepPlace ToModel(this PlanStepPlaceDto x) => new(
        x.Name,
        x.Kind,
        x.PlaceId,
        x.MapUrl,
        x.DirectionsUrl,
        x.Facts is { } f ? new PlanPlaceFacts(f.Category, f.Rating, f.RatingCount, f.PriceLevel, f.Latitude, f.Longitude, f.Address, f.OpenNow, f.PhotoName, f.WebsiteUrl) : null,
        x.DistanceFromPreviousMeters);

    public static PlanReminderOptionDto ToDto(this PlanReminderOption x) => new(x.LeadMinutes, x.Label, x.SendsAtLocal, x.SendsAtUtc, x.On, x.SentAt);

    public static PlanReminderOption ToModel(this PlanReminderOptionDto x) => new(x.LeadMinutes, x.Label, x.SendsAtLocal, x.SendsAtUtc, x.On, x.SentAt);

    public static PlanRemindersDto ToDto(this PlanReminders x) => new(x.Email, x.EmailConfirmed, x.Blocked, [.. x.Options.Select(o => o.ToDto())]);

    public static PlanReminders ToModel(this PlanRemindersDto x) => new(x.Email, x.EmailConfirmed, x.Blocked, [.. x.Options.Select(o => o.ToModel())]);

    public static SetPlanRemindersRequest ToModel(this SetPlanRemindersRequestDto x) => new(x.LeadMinutes);

    public static SetPlanRemindersRequestDto ToDto(this SetPlanRemindersRequest x) => new(x.LeadMinutes);
}
