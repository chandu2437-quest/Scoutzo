namespace Scoutzo.Modules.Discovery.BusinessObjects;

/// <param name="ItemId">The catalog title (a movie).</param>
/// <param name="Latitude">The viewer's position, for this request only; rounded, never stored or logged. Without it, the city.</param>
/// <param name="Date">The viewer's local date, "yyyy-MM-dd": today up to 13 days ahead.</param>
public sealed record ShowtimesRequest(
    Guid? ItemId,
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude,
    string? Date,
    string? TimeZone);

/// <summary>One screening, cinema-local "HH:mm".</summary>
public sealed record ShowtimeSlot(string Start, string? End);

/// <summary>A format as the provider names it, e.g. "Standard" or "IMAX".</summary>
public sealed record ShowtimeFormat(string Name, IReadOnlyList<ShowtimeSlot> Times);

/// <param name="Id">The provider's cinema id (for booking links).</param>
/// <param name="DistanceMeters">From the search point; null for test data or without coordinates.</param>
public sealed record ShowtimeCinema(string Id, string Name, string? Address, int? DistanceMeters, IReadOnlyList<ShowtimeFormat> Formats);

/// <summary>
/// Cinemas showing the movie near the viewer on the date, nearest first. Supported is false when no licensed provider covers
/// the country. No prices: the booking site shows them.
/// </summary>
/// <param name="IsTestData">The provider's sandbox (placeholder cinemas), labelled in the UI.</param>
/// <param name="FilmId">The provider's film id (for booking links); null when the movie isn't showing nearby.</param>
/// <param name="SearchLatitude">The (rounded) point searched around; sent back to resolve booking links.</param>
public sealed record ShowtimesResponse(
    bool Supported,
    string? Provider,
    string? Attribution,
    bool IsTestData,
    string Date,
    string? Near,
    string? FilmId,
    IReadOnlyList<ShowtimeCinema> Cinemas,
    string? Note,
    DateTimeOffset? CheckedAt,
    double? SearchLatitude,
    double? SearchLongitude);

/// <summary>A screening to buy tickets for, as returned by the showtimes search.</summary>
public sealed record BookingLinkRequest(
    string? Country,
    string? FilmId,
    string? CinemaId,
    string? Date,
    string? Start,
    double? Latitude,
    double? Longitude);

/// <summary>The provider's https booking page, checked just now; null with a note when it has none.</summary>
public sealed record BookingLinkResponse(string? Url, string? Provider, DateTimeOffset CheckedAt, string? Note);

/// <param name="Latitude">The viewer's position (for this request only); without it, the city.</param>
public sealed record NowShowingRequest(string? Country, string? City, double? Latitude, double? Longitude);

/// <summary>
/// Movies showing at cinemas near the viewer, in the provider's order (most popular first), as catalog titles. Films the
/// catalog lacks are imported from TMDB by IMDb id (a few per request); the rest appear once imported.
/// </summary>
public sealed record NowShowingResponse(
    bool Supported,
    string? Provider,
    string? Attribution,
    bool IsTestData,
    string? Near,
    IReadOnlyList<Scoutzo.Modules.Catalog.Contracts.CatalogItemSummary> Titles,
    DateTimeOffset? CheckedAt,
    string? Note);
