namespace Scoutzo.Modules.Plans.Endpoints.Dtos;

public sealed record HeadcountDto(int Confirmed, int Going, int Maybe, int Declined, int Pending, int ExtrasAwaitingApproval, int? Capacity, int? SpotsLeft);

public sealed record RsvpSettingsViewDto(bool AllowExtras, int MaxExtras, int? Capacity, bool RequireApproval, DateTime? Deadline);

public sealed record InvitationViewDto(
    Guid Id,
    string Name,
    string Status,
    string? ResponseName,
    int ExtrasRequested,
    int ExtrasApproved,
    string? Note,
    DateTimeOffset? RespondedAt,
    bool HasLink);

public sealed record PlanPeopleDto(RsvpSettingsViewDto Settings, HeadcountDto Headcount, IReadOnlyList<InvitationViewDto> Invitations);

public sealed record InvitationLinkDto(InvitationViewDto Invitation, string Token);

public sealed record AddInvitationRequestDto(string? Name);

public sealed record UpdateRsvpSettingsRequestDto(
    bool? AllowExtras,
    int? MaxExtras,
    int? Capacity,
    bool? ClearCapacity,
    bool? RequireApproval,
    DateTime? Deadline,
    bool? ClearDeadline);

public sealed record ExtrasDecisionRequestDto(bool? Approve);

public sealed record RespondRequestDto(string? Status, string? Name, int? Extras, string? Note);

public sealed record InviteViewDto(
    SharedPlanDto Plan,
    string InvitedAs,
    string Status,
    string? ResponseName,
    int ExtrasRequested,
    int ExtrasApproved,
    string? Note,
    bool AllowExtras,
    int MaxExtras,
    bool RequireApproval,
    DateTime? Deadline,
    bool Closed,
    int? SpotsLeft,
    int Going,
    int Maybe);
