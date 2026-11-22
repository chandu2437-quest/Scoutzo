namespace Scoutzo.Modules.Plans.BusinessObjects;

/// <summary>
/// One finding about a plan. <c>Code</c> is the kind (noDate, unknownCost, overlap, …); <c>Key</c> identifies this finding
/// (the code, plus the step for per-step findings) and is what scheduling acknowledges.
/// </summary>
public sealed record PlanIssue(string Code, string Key, string Message, string? Field = null, Guid? ItemId = null);

/// <summary>
/// A step time that happens twice because the clocks go back (e.g. 1:30 am on the night daylight saving ends). The person
/// picks which one; <c>Chosen</c> is the one saved now (earlier | later).
/// </summary>
public sealed record AmbiguousPlanTime(Guid ItemId, string Field, string ItemTitle, DateTime Local, int EarlierOffsetMinutes, int LaterOffsetMinutes, string Chosen);

/// <summary>
/// Derived, never stored: <c>Errors</c> block scheduling, <c>Warnings</c> need an explicit acknowledgement, ambiguous times
/// need a choice. <c>Ready</c> = nothing blocks scheduling. Scheduling is not booking.
/// </summary>
public sealed record PlanValidation(
    bool Ready,
    IReadOnlyList<PlanIssue> Errors,
    IReadOnlyList<PlanIssue> Warnings,
    IReadOnlyList<AmbiguousPlanTime> AmbiguousTimes,
    decimal? KnownTotal,
    int UnknownCostCount);

/// <summary>Which occurrence of an ambiguous local time a step means: earlier (before the clocks go back) or later.</summary>
public sealed record PlanTimeChoice(Guid ItemId, string Field, string Choice);

/// <summary>
/// Confirms scheduling: the warning keys the person saw and accepted, and a choice for every ambiguous time. The plan's date,
/// times and zone are the saved ones (save first, then schedule).
/// </summary>
public sealed record SchedulePlanRequest(IReadOnlyList<string>? AcknowledgedWarnings = null, IReadOnlyList<PlanTimeChoice>? TimeChoices = null);

/// <summary>The scheduled plan, or (when something blocks it or wasn't acknowledged) the current validation.</summary>
internal sealed record ScheduleOutcome(PlanDetails? Plan, PlanValidation? Validation);

public static class TimeChoices
{
    public const string Earlier = "earlier";
    public const string Later = "later";
}

/// <summary>An iCalendar (.ics) export and its suggested file name.</summary>
internal sealed record PlanCalendarFile(string FileName, string Content);
