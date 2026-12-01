using System.ComponentModel.DataAnnotations;
using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// Per-user limits, bound from config section <c>Plans:Limits</c>. Everyone gets the free limits today; a paid tier
/// can later raise them per user without changing callers.
/// </summary>
public sealed class Limits
{
    public const string Section = "Plans:Limits";

    public const int MaxTitleLength = PlanRecord.MaxTitleLength;

    public const int MaxNotesLength = PlanRecord.MaxNotesLength;

    [Range(1, 10_000)]
    public int MaxPlans { get; set; } = 100;

    [Range(1, 200)]
    public int MaxItemsPerPlan { get; set; } = 30;

    /// <summary>Guests on an event (names only).</summary>
    public const int MaxGuests = PlanRecord.MaxGuests;

    public const int MaxGuestNameLength = PlanRecord.MaxGuestNameLength;
}
