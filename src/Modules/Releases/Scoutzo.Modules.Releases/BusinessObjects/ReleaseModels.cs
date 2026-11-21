using Scoutzo.Modules.Releases.Contracts;

namespace Scoutzo.Modules.Releases.BusinessObjects;

public enum ReleaseOrder
{
    /// <summary>Soonest first (calendars of upcoming releases).</summary>
    Asc,

    /// <summary>Most recent first (what has just come out).</summary>
    Desc,
}

/// <param name="Language">ISO 639-1 original language of the title, e.g. <c>te</c>.</param>
public sealed record ReleaseCalendarQuery(
    string Country,
    ReleaseChannel? Channel,
    DateOnly From,
    DateOnly To,
    string? Language,
    ReleaseOrder Order,
    int Page,
    int PageSize);

/// <summary>A release in the calendar, with enough of the title to show a card.</summary>
/// <param name="ProviderId">The streaming service, when a licensed availability feed names it. Null for now.</param>
/// <param name="Note">The source's note, e.g. "Re-release" or a service name in the source's own words.</param>
public sealed record ReleaseCalendarEntry(
    Guid ItemId,
    string Title,
    string Kind,
    string? PosterPath,
    string OriginalLanguage,
    double VoteAverage,
    string Country,
    ReleaseChannel Channel,
    string? ProviderId,
    string? ProviderName,
    DateOnly ReleaseDate,
    ReleaseConfidence Confidence,
    string? Note,
    string Source,
    DateTimeOffset LastVerifiedAt);

/// <summary>All known releases of one title in one country.</summary>
public sealed record ItemReleases(Guid ItemId, string Country, IReadOnlyList<ItemRelease> Releases);

public sealed record ItemRelease(
    ReleaseChannel Channel,
    DateOnly ReleaseDate,
    ReleaseConfidence Confidence,
    string? Note,
    string Source,
    DateTimeOffset LastVerifiedAt);

/// <summary>A stored release event, as the repository returns it.</summary>
public sealed record ReleaseEventRecord(
    Guid ItemId,
    string Country,
    ReleaseChannel Channel,
    DateOnly ReleaseDate,
    string? Note,
    string Source,
    DateTimeOffset LastVerifiedAt);
