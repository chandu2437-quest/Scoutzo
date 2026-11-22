namespace Scoutzo.Modules.Plans.BusinessObjects;

/// <summary>An invited guest and their answer (pending | going | maybe | declined).</summary>
internal sealed class InvitationRecord
{
    public const int MaxResponseNameLength = 80;
    public const int MaxNoteLength = 500;
    public const int MaxExtras = 5;

    public Guid Id { get; init; }

    public Guid PlanId { get; init; }

    public string Name { get; set; } = "";

    public byte[]? TokenHash { get; set; }

    public DateTimeOffset CreatedAt { get; init; }

    public string Status { get; set; } = RsvpStatus.Pending;

    public string? ResponseName { get; set; }

    public int ExtrasRequested { get; set; }

    public int ExtrasApproved { get; set; }

    public string? Note { get; set; }

    public DateTimeOffset? RespondedAt { get; set; }
}

internal static class RsvpStatus
{
    public const string Pending = "pending";
    public const string Going = "going";
    public const string Maybe = "maybe";
    public const string Declined = "declined";
}

/// <summary>The organizer's RSVP rules; <see cref="Version"/> is the concurrency token (empty when not saved yet).</summary>
internal sealed class RsvpSettingsRecord
{
    public bool AllowExtras { get; set; }

    public int MaxExtras { get; set; }

    public int? Capacity { get; set; }

    public bool RequireApproval { get; set; }

    public DateTimeOffset? DeadlineUtc { get; set; }

    public DateTime? DeadlineLocal { get; set; }

    public byte[] Version { get; set; } = [];
}

/// <summary>
/// Who's coming. Confirmed = the organizer + guests going + their approved extras. Maybe and extras waiting for approval
/// are counted apart and never added to confirmed.
/// </summary>
public sealed record Headcount(int Confirmed, int Going, int Maybe, int Declined, int Pending, int ExtrasAwaitingApproval, int? Capacity, int? SpotsLeft);

public sealed record RsvpSettingsView(bool AllowExtras, int MaxExtras, int? Capacity, bool RequireApproval, DateTime? Deadline);

/// <param name="HasLink">A personal link exists (it's shown only when made).</param>
public sealed record InvitationView(
    Guid Id,
    string Name,
    string Status,
    string? ResponseName,
    int ExtrasRequested,
    int ExtrasApproved,
    string? Note,
    DateTimeOffset? RespondedAt,
    bool HasLink);

/// <summary>The organizer's people panel.</summary>
public sealed record PlanPeople(RsvpSettingsView Settings, Headcount Headcount, IReadOnlyList<InvitationView> Invitations);

/// <summary>A personal invite link: the token is returned once, only its hash is stored.</summary>
public sealed record InvitationLink(InvitationView Invitation, string Token);

public sealed record AddInvitationRequest(string? Name);

/// <summary>Only fields sent change. Deadline is a local date-time in the plan's time zone.</summary>
public sealed record UpdateRsvpSettingsRequest(
    bool? AllowExtras,
    int? MaxExtras,
    int? Capacity,
    bool? ClearCapacity,
    bool? RequireApproval,
    DateTime? Deadline,
    bool? ClearDeadline);

public sealed record ExtrasDecisionRequest(bool? Approve);

/// <param name="Status">going | maybe | declined.</param>
/// <param name="Extras">Extra guests they'd bring (0 when not allowed).</param>
public sealed record RespondRequest(string? Status, string? Name, int? Extras, string? Note);

/// <summary>What a guest sees with their personal link: the plan (as on a share link) and their own answer.</summary>
public sealed record InviteView(
    SharedPlan Plan,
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
