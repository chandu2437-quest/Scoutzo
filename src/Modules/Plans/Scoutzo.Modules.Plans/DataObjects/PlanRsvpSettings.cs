namespace Scoutzo.Modules.Plans.DataObjects;

/// <summary>
/// The organizer's RSVP rules for a plan. Every answer and approval also bumps this row's version, so two guests can't
/// both take the last spot (the second save fails and is re-checked).
/// </summary>
internal sealed class PlanRsvpSettings
{
    public Guid PlanId { get; set; }

    public bool AllowExtras { get; set; }

    /// <summary>Extra guests each invite may bring (0–5).</summary>
    public int MaxExtras { get; set; }

    /// <summary>Most people in total, the organizer included; null = no limit.</summary>
    public int? Capacity { get; set; }

    /// <summary>Extras need the organizer's approval.</summary>
    public bool RequireApproval { get; set; }

    /// <summary>Answers close at this instant (from a local time in the plan's zone); null = until the plan.</summary>
    public DateTimeOffset? DeadlineUtc { get; set; }

    public DateTime? DeadlineLocal { get; set; }

    /// <summary>Bumped on every answer or approval, so concurrent ones conflict on <see cref="Version"/>.</summary>
    public int Revision { get; set; }

    public byte[] Version { get; set; } = [];
}
