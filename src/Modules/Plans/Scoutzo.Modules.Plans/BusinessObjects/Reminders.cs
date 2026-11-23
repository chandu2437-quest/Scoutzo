namespace Scoutzo.Modules.Plans.BusinessObjects;

/// <summary>A reminder the owner opted into, with its delivery state (see the PlanReminder table).</summary>
internal sealed class ReminderRecord
{
    public Guid Id { get; init; }

    public Guid PlanId { get; init; }

    public Guid OwnerId { get; init; }

    public int LeadMinutes { get; init; }

    public string Channel { get; init; } = ReminderLeads.Email;

    public DateTimeOffset? SentForStartUtc { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset? AttemptStartUtc { get; set; }

    public int Attempts { get; set; }

    public DateTimeOffset? NextAttemptAt { get; set; }

    public DateTimeOffset? GaveUpForStartUtc { get; set; }

    public string? LastError { get; set; }
}

public static class ReminderLeads
{
    public const string Email = "email";
    public const int DayBefore = 24 * 60;
    public const int TwoHours = 120;

    public static readonly int[] All = [DayBefore, TwoHours];
}

/// <summary>One reminder choice for a plan: when it would go out, and whether it's on.</summary>
public sealed record PlanReminderOption(int LeadMinutes, string Label, DateTime? SendsAtLocal, DateTimeOffset? SendsAtUtc, bool On, DateTimeOffset? SentAt);

/// <summary>
/// The plan's reminder settings for its owner. <c>Blocked</c> says why reminders can't be turned on yet: notScheduled,
/// noDate, emailUnconfirmed (null = they can).
/// </summary>
public sealed record PlanReminders(string? Email, bool EmailConfirmed, string? Blocked, IReadOnlyList<PlanReminderOption> Options);

/// <summary>Which reminders the owner wants (lead minutes; empty = none).</summary>
public sealed record SetPlanRemindersRequest(IReadOnlyList<int>? LeadMinutes);

/// <summary>
/// The reminder Worker's wake-up note (kept outside the database, so checking it never wakes the database): the Worker
/// opens the database only once <see cref="CheckAfter"/> has passed or <see cref="LastCheck"/> is a day old.
/// </summary>
/// <param name="CheckAfter">The earliest a reminder could need sending; "now" when the API changed something.</param>
/// <param name="LastCheck">When the Worker last checked the database.</param>
public sealed record ReminderWakeup(DateTimeOffset CheckAfter, DateTimeOffset LastCheck);

/// <summary>The note and its version, for a conditional write.</summary>
internal sealed record ReminderWakeupRead(ReminderWakeup? Note, string? Version);
