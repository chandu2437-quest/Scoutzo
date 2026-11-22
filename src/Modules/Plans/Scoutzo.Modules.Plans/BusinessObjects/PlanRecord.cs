using Scoutzo.Modules.Plans.Contracts;

namespace Scoutzo.Modules.Plans.BusinessObjects;

/// <summary>
/// A user's plan as the manager works with it: an ordered list of items on one or more local dates, in one IANA time zone.
/// Item times are kept as the local time the user picked (the source of truth) plus the UTC instant derived from
/// <see cref="TimeZoneId"/>, which reminders use. Loaded and saved by the repository; <see cref="RowVersion"/> is the
/// version it was read at, so a save fails if someone else changed the plan meanwhile.
/// </summary>
internal sealed class PlanRecord
{
    public const int MaxTitleLength = 120;
    public const int MaxNotesLength = 1000;
    public const int MaxPlaceIdLength = 300;
    /// <summary>Share link tokens: 43 characters (256 bits) now; 22 (128 bits) for links made before.</summary>
    public const int ShareTokenLength = 43;
    public const int OldShareTokenLength = 22;
    public const int MaxAreaLength = 100;
    public const int MaxPartySize = 100;
    public const int MaxGuests = 20;
    public const int MaxGuestNameLength = 50;

    private readonly List<PlanItemRecord> _items;

    public PlanRecord(
        Guid id,
        Guid ownerId,
        string title,
        string? occasion,
        PlanStatus status,
        string timeZoneId,
        DateOnly? startDate,
        DateOnly? endDate,
        decimal? budgetAmount,
        string? currency,
        string? notes,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        byte[] rowVersion,
        IEnumerable<PlanItemRecord> items)
    {
        Id = id;
        OwnerId = ownerId;
        Title = title;
        Occasion = occasion;
        Status = status;
        TimeZoneId = timeZoneId;
        StartDate = startDate;
        EndDate = endDate;
        BudgetAmount = budgetAmount;
        Currency = currency;
        Notes = notes;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        RowVersion = rowVersion;
        _items = [.. items];
    }

    /// <summary>A new, empty draft plan.</summary>
    public static PlanRecord Create(Guid ownerId, string title, string? occasion, string timeZoneId, string? currency, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), ownerId, title, occasion, PlanStatus.Draft, timeZoneId, null, null, null, currency, null, now, now, [], []);

    public Guid Id { get; }

    public Guid OwnerId { get; }

    public string Title { get; set; }

    /// <summary>The occasion code it was planned for (e.g. "weekend"), if any.</summary>
    public string? Occasion { get; }

    public PlanStatus Status { get; set; }

    public string TimeZoneId { get; set; }

    /// <summary>First local date of the plan.</summary>
    public DateOnly? StartDate { get; set; }

    /// <summary>Last local date (same as <see cref="StartDate"/> for a one-day plan).</summary>
    public DateOnly? EndDate { get; set; }

    public decimal? BudgetAmount { get; set; }

    /// <summary>ISO 4217, for the budget and estimated costs.</summary>
    public string? Currency { get; set; }

    public string? Notes { get; set; }

    /// <summary>The event's local start and end time.</summary>
    public TimeOnly? StartTime { get; set; }

    public TimeOnly? EndTime { get; set; }

    public string? Area { get; set; }

    /// <summary>How many people the plan is for (1–<see cref="MaxPartySize"/>).</summary>
    public int PartySize { get; set; } = 1;

    /// <summary>The client's draft id it was created from (idempotent create), if any.</summary>
    public Guid? ClientDraftId { get; set; }

    /// <summary>Who's coming (names only).</summary>
    public List<string> Guests { get; set; } = [];

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public byte[] RowVersion { get; set; }

    public IReadOnlyList<PlanItemRecord> Items => _items;

    public IEnumerable<PlanItemRecord> OrderedItems => _items.OrderBy(i => i.Sequence);

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    /// <summary>Adds an item at the end.</summary>
    public PlanItemRecord AddItem(PlanItemType type, Guid? referenceId, string title, DateTimeOffset now)
    {
        var item = new PlanItemRecord(Guid.CreateVersion7(now), _items.Count == 0 ? 0 : _items.Max(i => i.Sequence) + 1, type, referenceId, title);
        _items.Add(item);
        return item;
    }

    /// <summary>Removes an item and closes the gap in the order.</summary>
    public void RemoveItem(PlanItemRecord item)
    {
        _items.Remove(item);
        var sequence = 0;
        foreach (var remaining in OrderedItems.ToList())
        {
            remaining.Sequence = sequence++;
        }
    }

    /// <summary>Replaces every item with the given ones, in this order (the whole itinerary is saved at once).</summary>
    public void ReplaceItems(IReadOnlyList<PlanItemRecord> items)
    {
        _items.Clear();
        for (var i = 0; i < items.Count; i++)
        {
            items[i].Sequence = i;
            _items.Add(items[i]);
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
internal sealed class PlanItemRecord(Guid id, int sequence, PlanItemType itemType, Guid? referenceId, string title)
{
    public Guid Id { get; } = id;

    public int Sequence { get; set; } = sequence;

    public PlanItemType ItemType { get; } = itemType;

    /// <summary>The experience or catalog title id; null for custom items.</summary>
    public Guid? ReferenceId { get; } = referenceId;

    public string Title { get; set; } = title;

    /// <summary>Local wall-clock time in the plan's time zone (DateTimeKind.Unspecified).</summary>
    public DateTime? StartsAtLocal { get; private set; }

    public DateTime? EndsAtLocal { get; private set; }

    public DateTimeOffset? StartsAtUtc { get; private set; }

    public DateTimeOffset? EndsAtUtc { get; private set; }

    /// <summary>The amount as entered: for the whole group, or per person (<see cref="CostBasis"/>).</summary>
    public decimal? EstimatedCost { get; set; }

    /// <summary><see cref="CostBases.Group"/> or <see cref="CostBases.PerPerson"/>.</summary>
    public string CostBasis { get; set; } = CostBases.Group;

    /// <summary>People a per-person cost is for; null = the plan's party size.</summary>
    public int? Quantity { get; set; }

    /// <summary>How long the step takes (an estimate), when known.</summary>
    public int? DurationMinutes { get; set; }

    /// <summary>The step's cost for the whole group: per person × people, or the flat amount; null when unknown.</summary>
    public decimal? GroupCost(int partySize) =>
        EstimatedCost is not { } cost ? null : CostBasis == CostBases.PerPerson ? cost * (Quantity ?? partySize) : cost;

    public string? Notes { get; set; }

    /// <summary>The place provider's id for where this step happens (null without one, or for a place picked by name only).</summary>
    public string? PlaceId { get; private set; }

    /// <summary>The place's name, as the user's label.</summary>
    public string? PlaceName { get; private set; }

    /// <summary>Our label for the place: restaurant | activity | getaway (null when not known).</summary>
    public string? PlaceKind { get; private set; }

    /// <summary>What the step is: restaurant | activity | movie | idea | custom; null for steps saved before kinds existed.</summary>
    public string? StepKind { get; set; }

    public void SetPlace(string? placeId, string? placeName, string? placeKind = null)
    {
        PlaceId = placeId;
        PlaceName = placeName;
        PlaceKind = placeName is null ? null : placeKind;
    }

    public void Schedule(DateTime? startsLocal, DateTimeOffset? startsUtc, DateTime? endsLocal, DateTimeOffset? endsUtc)
    {
        StartsAtLocal = startsLocal;
        StartsAtUtc = startsUtc;
        EndsAtLocal = endsLocal;
        EndsAtUtc = endsUtc;
    }
}

/// <summary>How a step's estimated cost is counted.</summary>
public static class CostBases
{
    public const string Group = "group";
    public const string PerPerson = "perPerson";

    /// <summary>Longest a step can be estimated to take (a full day).</summary>
    public const int MaxDurationMinutes = 24 * 60;
}
