using Scoutzo.Modules.Plans.Contracts;

namespace Scoutzo.Modules.Plans.DataObjects;

/// <summary>Table row: a user's plan. The rules for changing a plan live in the manager and <c>PlanRecord</c>.</summary>
internal sealed class Plan
{
    private readonly List<PlanItem> _items = [];

    private Plan()
    {
    }

    public Plan(Guid id, Guid ownerId, string? occasion, DateTimeOffset createdAt)
    {
        Id = id;
        OwnerId = ownerId;
        Occasion = occasion;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public string Title { get; set; } = "";

    /// <summary>The occasion code it was planned for (e.g. "weekend"), if any.</summary>
    public string? Occasion { get; private set; }

    public PlanStatus Status { get; set; }

    public string TimeZoneId { get; set; } = "";

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    public decimal? BudgetAmount { get; set; }

    /// <summary>ISO 4217, for the budget and estimated costs.</summary>
    public string? Currency { get; set; }

    public string? Notes { get; set; }

    /// <summary>The event's local start and end time (on <see cref="StartDate"/>), when set.</summary>
    public TimeOnly? StartTime { get; set; }

    public TimeOnly? EndTime { get; set; }

    /// <summary>Where the event is, in the user's words (e.g. "Gachibowli").</summary>
    public string? Area { get; set; }

    /// <summary>How many people the plan is for (1–100), used for per-person estimates.</summary>
    public int PartySize { get; set; } = 1;

    /// <summary>The client's id for the draft this plan was created from: creating twice with it returns the same plan.</summary>
    public Guid? ClientDraftId { get; set; }

    /// <summary>Who's coming: names only, as a JSON array (no accounts, no contact details).</summary>
    public string? GuestsJson { get; set; }

    /// <summary>Secret for the read-only share link (/p/{token}); null when the plan isn't shared.</summary>
    /// <summary>Old plain-text share tokens; no longer used (links live in PlanShares, hashed). Kept empty for rollback.</summary>
    public string? ShareToken { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Optimistic concurrency token (collaborative editing arrives with sharing).</summary>
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>The plan's items (EF writes through the backing field).</summary>
    public List<PlanItem> Items => _items;
}

/// <summary>Table row: one step of a plan.</summary>
internal sealed class PlanItem
{
    private PlanItem()
    {
    }

    public PlanItem(Guid id, Guid planId, PlanItemType type, Guid? referenceId)
    {
        Id = id;
        PlanId = planId;
        ItemType = type;
        ReferenceId = referenceId;
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public int Sequence { get; set; }

    public PlanItemType ItemType { get; private set; }

    /// <summary>The experience or catalog title id; null for custom items.</summary>
    public Guid? ReferenceId { get; private set; }

    public string Title { get; set; } = "";

    /// <summary>Local wall-clock time in the plan's time zone (DateTimeKind.Unspecified).</summary>
    public DateTime? StartsAtLocal { get; set; }

    public DateTime? EndsAtLocal { get; set; }

    public DateTimeOffset? StartsAtUtc { get; set; }

    public DateTimeOffset? EndsAtUtc { get; set; }

    public decimal? EstimatedCost { get; set; }

    /// <summary>"perPerson" when <see cref="EstimatedCost"/> is per person; null = for the whole group.</summary>
    public string? CostBasis { get; set; }

    /// <summary>People the per-person cost is for; null = the plan's party size.</summary>
    public int? Quantity { get; set; }

    /// <summary>How long the step takes (an estimate), when known.</summary>
    public int? DurationMinutes { get; set; }

    public string? Notes { get; set; }

    /// <summary>Where the step happens: the places provider's id (the only provider data we may keep) …</summary>
    public string? PlaceId { get; set; }

    /// <summary>… and the place's name as the user's own label.</summary>
    public string? PlaceName { get; set; }

    /// <summary>Our own label for what the place is: restaurant | activity | getaway (picked with the place).</summary>
    public string? PlaceKind { get; set; }

    /// <summary>What the step is: restaurant | activity | movie | idea | custom (kept for placeholders, before a venue is chosen).</summary>
    public string? StepKind { get; set; }
}
