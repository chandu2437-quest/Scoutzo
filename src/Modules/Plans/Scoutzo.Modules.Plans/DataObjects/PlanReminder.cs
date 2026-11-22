namespace Scoutzo.Modules.Plans.DataObjects;

/// <summary>
/// A reminder the plan's owner opted into ("the day before", "2 hours before"), and its delivery state. The due time is
/// never stored: the Worker works it out from the plan as it is when it runs, so a changed date or time moves the
/// reminder and a cancelled plan sends nothing. "For start" fields record which plan start a delivery was for.
/// </summary>
internal sealed class PlanReminder
{
    public Guid Id { get; set; }

    public Guid PlanId { get; set; }

    /// <summary>The plan's owner, the only recipient for now.</summary>
    public Guid OwnerId { get; set; }

    /// <summary>How long before the plan starts: 1440 (the day before) or 120 (2 hours before).</summary>
    public int LeadMinutes { get; set; }

    /// <summary>email (the only channel for now).</summary>
    public string Channel { get; set; } = "email";

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The plan start this reminder was last sent (or deliberately skipped) for; a different start sends again.</summary>
    public DateTimeOffset? SentForStartUtc { get; set; }

    /// <summary>When it was sent; null when skipped (e.g. a closer reminder went out instead).</summary>
    public DateTimeOffset? SentAt { get; set; }

    /// <summary>The plan start that <see cref="Attempts"/> refer to.</summary>
    public DateTimeOffset? AttemptStartUtc { get; set; }

    public int Attempts { get; set; }

    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>A Worker instance is sending it until then; others leave it alone.</summary>
    public DateTimeOffset? LeaseUntil { get; set; }

    /// <summary>Retries ran out (or the email can't be used) for this plan start: dead-lettered, never retried for it.</summary>
    public DateTimeOffset? GaveUpForStartUtc { get; set; }

    /// <summary>Short reason of the last failure; never an address or a link.</summary>
    public string? LastError { get; set; }
}
