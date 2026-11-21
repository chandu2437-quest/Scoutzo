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

    public string? Notes { get; set; }
}
