using BingeRadar.Modules.Releases.Contracts;

namespace BingeRadar.Modules.Releases.Domain;

/// <summary>One dated release of a catalog title in one country, as reported by one source.</summary>
internal sealed class ReleaseEvent
{
    private ReleaseEvent()
    {
    }

    public ReleaseEvent(Guid itemId, string country, ReleaseChannel channel, DateOnly releaseDate, string? note, string source, DateTimeOffset verifiedAt)
    {
        Id = Guid.CreateVersion7(verifiedAt);
        ItemId = itemId;
        Country = country;
        Channel = channel;
        ReleaseDate = releaseDate;
        Note = note;
        Source = source;
        LastVerifiedAt = verifiedAt;
    }

    public Guid Id { get; private set; }

    /// <summary>Catalog item id (owned by the Catalog module; no foreign key across schemas).</summary>
    public Guid ItemId { get; private set; }

    public string Country { get; private set; } = "";
    public ReleaseChannel Channel { get; private set; }
    public DateOnly ReleaseDate { get; private set; }
    public string? Note { get; private set; }
    public string Source { get; private set; } = "";
    public DateTimeOffset LastVerifiedAt { get; private set; }

    public ReleaseConfidence ConfidenceOn(DateOnly today) =>
        ReleaseDate <= today ? ReleaseConfidence.Confirmed : ReleaseConfidence.Tentative;
}
