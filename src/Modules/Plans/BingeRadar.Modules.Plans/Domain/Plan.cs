using BingeRadar.Modules.Plans.Contracts;

namespace BingeRadar.Modules.Plans.Domain;

/// <summary>
/// A user's plan: an ordered list of items on one or more local dates, in one IANA time zone. Item times are kept as
/// the local time the user picked (the source of truth) plus the UTC instant derived from <see cref="TimeZoneId"/>,
/// which reminders use. Changing the time zone keeps local times and recomputes the instants.
/// </summary>
internal sealed class Plan
{
    private readonly List<PlanItem> _items = [];

    private Plan()
    {
    }

    public Plan(Guid ownerId, string title, string? occasion, string timeZoneId, string? currency, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        OwnerId = ownerId;
        Title = title;
        Occasion = occasion;
        TimeZoneId = timeZoneId;
        Currency = currency;
        Status = PlanStatus.Draft;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public Guid Id { get; private set; }

    public Guid OwnerId { get; private set; }

    public string Title { get; set; } = "";

    /// <summary>The occasion code it was planned for (e.g. "weekend"), if any.</summary>
    public string? Occasion { get; private set; }

    public PlanStatus Status { get; set; }

    public string TimeZoneId { get; set; } = "";

    /// <summary>First local date of the plan.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Last local date (same as <see cref="StartDate"/> for a one-day plan).</summary>
    public DateOnly? EndDate { get; set; }

    public decimal? BudgetAmount { get; set; }

    /// <summary>ISO 4217, for the budget and estimated costs.</summary>
    public string? Currency { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Optimistic concurrency token (collaborative editing arrives with sharing).</summary>
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<PlanItem> Items => _items;

    public IEnumerable<PlanItem> OrderedItems => _items.OrderBy(i => i.Sequence);

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    public PlanItem AddItem(PlanItemType type, Guid? referenceId, string title, DateTimeOffset now)
    {
        var item = new PlanItem(Id, _items.Count == 0 ? 0 : _items.Max(i => i.Sequence) + 1, type, referenceId, title, now);
        _items.Add(item);
        return item;
    }

    public void RemoveItem(PlanItem item)
    {
        _items.Remove(item);
        var sequence = 0;
        foreach (var remaining in OrderedItems.ToList())
        {
            remaining.Sequence = sequence++;
        }
    }

    /// <summary>Puts the items in the given order. The caller checks it lists exactly this plan's items.</summary>
    public void Reorder(IReadOnlyList<Guid> itemIds)
    {
        for (var i = 0; i < itemIds.Count; i++)
        {
            _items.Single(x => x.Id == itemIds[i]).Sequence = i;
        }
    }
}

/// <summary>One step of a plan. Ideas and titles keep a title snapshot in case the source later disappears.</summary>
internal sealed class PlanItem
{
    private PlanItem()
    {
    }

    public PlanItem(Guid planId, int sequence, PlanItemType type, Guid? referenceId, string title, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        PlanId = planId;
        Sequence = sequence;
        ItemType = type;
        ReferenceId = referenceId;
        Title = title;
    }

    public Guid Id { get; private set; }

    public Guid PlanId { get; private set; }

    public int Sequence { get; set; }

    public PlanItemType ItemType { get; private set; }

    /// <summary>The experience or catalog title id; null for custom items.</summary>
    public Guid? ReferenceId { get; private set; }

    public string Title { get; set; } = "";

    /// <summary>Local wall-clock time in the plan's time zone (DateTimeKind.Unspecified).</summary>
    public DateTime? StartsAtLocal { get; private set; }

    public DateTime? EndsAtLocal { get; private set; }

    public DateTimeOffset? StartsAtUtc { get; private set; }

    public DateTimeOffset? EndsAtUtc { get; private set; }

    public decimal? EstimatedCost { get; set; }

    public string? Notes { get; set; }

    public void Schedule(DateTime? startsLocal, DateTimeOffset? startsUtc, DateTime? endsLocal, DateTimeOffset? endsUtc)
    {
        StartsAtLocal = startsLocal;
        StartsAtUtc = startsUtc;
        EndsAtLocal = endsLocal;
        EndsAtUtc = endsUtc;
    }
}
