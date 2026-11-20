namespace BingeRadar.Modules.Plans.Contracts;

/// <summary>A plan's lifecycle. Only a plan with a date can be scheduled.</summary>
public enum PlanStatus
{
    Draft,
    Scheduled,
    Completed,
    Cancelled,
}

/// <summary>What a plan item points at: an idea (Experiences), a movie or series (Catalog), or the viewer's own text.</summary>
public enum PlanItemType
{
    Experience,
    Title,
    Custom,
}
