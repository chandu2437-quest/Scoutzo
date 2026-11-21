using Scoutzo.Modules.Availability.Contracts;

namespace Scoutzo.Modules.Availability.DataObjects;

/// <summary>
/// Table row: one way to watch a title (provider × access type) in one country, as one source reports it, with when we first
/// saw it and when we last confirmed it. A row that stops appearing gets <see cref="RemovedAt"/>; if it comes back, a new spell
/// starts (first observed again).
/// </summary>
internal sealed class AvailabilityOffer
{
    private AvailabilityOffer()
    {
    }

    public AvailabilityOffer(Guid itemId, string country, string providerId, AccessType accessType, string source, bool seenAtFirstCheck, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7(now);
        ItemId = itemId;
        Country = country;
        ProviderId = providerId;
        AccessType = accessType;
        Source = source;
        SeenAtFirstCheck = seenAtFirstCheck;
        FirstObservedAt = now;
        LastVerifiedAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>Catalog item id (owned by the Catalog module; no foreign key across schemas).</summary>
    public Guid ItemId { get; private set; }

    public string Country { get; private set; } = "";
    public string ProviderId { get; private set; } = "";
    public string ProviderName { get; set; } = "";
    public string? LogoPath { get; set; }
    public AccessType AccessType { get; private set; }

    /// <summary>The source's page for the title in this country (not a per-provider deep link).</summary>
    public string? Link { get; set; }

    public int DisplayPriority { get; set; }
    public string Source { get; private set; } = "";

    /// <summary>
    /// True when the offer was already there the first time we checked the title: its real start is unknown, so it never counts
    /// as "new" and no start date is shown.
    /// </summary>
    public bool SeenAtFirstCheck { get; private set; }

    public DateTimeOffset FirstObservedAt { get; private set; }
    public DateTimeOffset LastVerifiedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; private set; }

    public void MarkRemoved(DateTimeOffset now) => RemovedAt = now;

    /// <summary>Back after being removed: a new spell, first observed now.</summary>
    public void Reappear(DateTimeOffset now)
    {
        RemovedAt = null;
        SeenAtFirstCheck = false;
        FirstObservedAt = now;
        LastVerifiedAt = now;
    }
}

/// <summary>Table row: when a title's offers were last fetched from the source (all countries at once).</summary>
internal sealed class AvailabilityCheck
{
    private AvailabilityCheck()
    {
    }

    public AvailabilityCheck(Guid itemId, string source, DateTimeOffset checkedAt)
    {
        ItemId = itemId;
        Source = source;
        CheckedAt = checkedAt;
    }

    public Guid ItemId { get; private set; }
    public string Source { get; private set; } = "";
    public DateTimeOffset CheckedAt { get; set; }
}
