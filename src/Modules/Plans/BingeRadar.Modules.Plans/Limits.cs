namespace BingeRadar.Modules.Plans;

/// <summary>
/// Per-user limits, bound from config section <c>Plans:Limits</c>. Everyone gets the free limits today; a paid tier
/// can later raise them per user without changing callers.
/// </summary>
public sealed class Limits
{
    public const int MaxTitleLength = 120;

    public const int MaxNotesLength = 1000;

    public int MaxPlans { get; set; } = 100;

    public int MaxItemsPerPlan { get; set; } = 30;
}
