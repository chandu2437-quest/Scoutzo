using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Endpoints.Dtos;

namespace Scoutzo.Modules.Plans.Endpoints.Mappings;

internal static class RsvpDtoMappings
{
    public static HeadcountDto ToDto(this Headcount x) =>
        new(x.Confirmed, x.Going, x.Maybe, x.Declined, x.Pending, x.ExtrasAwaitingApproval, x.Capacity, x.SpotsLeft);

    public static RsvpSettingsViewDto ToDto(this RsvpSettingsView x) => new(x.AllowExtras, x.MaxExtras, x.Capacity, x.RequireApproval, x.Deadline);

    public static InvitationViewDto ToDto(this InvitationView x) =>
        new(x.Id, x.Name, x.Status, x.ResponseName, x.ExtrasRequested, x.ExtrasApproved, x.Note, x.RespondedAt, x.HasLink);

    public static PlanPeopleDto ToDto(this PlanPeople x) => new(x.Settings.ToDto(), x.Headcount.ToDto(), [.. x.Invitations.Select(i => i.ToDto())]);

    public static InvitationLinkDto ToDto(this InvitationLink x) => new(x.Invitation.ToDto(), x.Token);

    public static AddInvitationRequest ToModel(this AddInvitationRequestDto x) => new(x.Name);

    public static UpdateRsvpSettingsRequest ToModel(this UpdateRsvpSettingsRequestDto x) =>
        new(x.AllowExtras, x.MaxExtras, x.Capacity, x.ClearCapacity, x.RequireApproval, x.Deadline, x.ClearDeadline);

    public static ExtrasDecisionRequest ToModel(this ExtrasDecisionRequestDto x) => new(x.Approve);

    public static RespondRequest ToModel(this RespondRequestDto x) => new(x.Status, x.Name, x.Extras, x.Note);

    public static InviteViewDto ToDto(this InviteView x) => new(
        x.Plan.ToDto(), x.InvitedAs, x.Status, x.ResponseName, x.ExtrasRequested, x.ExtrasApproved, x.Note,
        x.AllowExtras, x.MaxExtras, x.RequireApproval, x.Deadline, x.Closed, x.SpotsLeft, x.Going, x.Maybe);
}
