namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>Which cinemas near a point show one movie on one local date.</summary>
/// <param name="ImdbId">The trusted id to match the provider's film by, e.g. "tt3659388". Without it, only an exact,
/// unique title match counts (spec v1.1 §6: trusted ids first).</param>
/// <param name="Latitude">Where to search around (the viewer's rounded position, or their city); never stored or logged.</param>
public sealed record ShowtimeQuery(
    string Country,
    string? ImdbId,
    string Title,
    DateOnly Date,
    double Latitude,
    double Longitude,
    int Limit);

/// <summary>One screening, in the cinema's local time ("HH:mm"); End is the provider's, when it gives one.</summary>
public sealed record ProviderScreening(string Start, string? End);

/// <summary>Screenings of one format at a cinema, e.g. "Standard", "IMAX 3D", as the provider names it.</summary>
public sealed record ProviderScreeningFormat(string Name, IReadOnlyList<ProviderScreening> Screenings);

/// <summary>A cinema with its screenings of the movie on the date. Ids are the provider's.</summary>
public sealed record ProviderCinemaShowtimes(
    string CinemaId,
    string Name,
    string? Address,
    string? City,
    double? Latitude,
    double? Longitude,
    IReadOnlyList<ProviderScreeningFormat> Formats);

/// <summary>
/// Showtimes as the provider reported them. No prices: the provider's showtimes carry none, so the UI points to the booking
/// site instead of guessing. <see cref="FilmId"/> is null when the movie isn't showing nearby (or couldn't be matched).
/// </summary>
/// <param name="IsTestData">The provider's sandbox: placeholder cinemas, labelled as such in the UI.</param>
public sealed record ShowtimeResult(
    string ProviderName,
    string? Attribution,
    bool IsTestData,
    string? FilmId,
    IReadOnlyList<ProviderCinemaShowtimes> Cinemas,
    DateTimeOffset RetrievedAtUtc);

/// <summary>A screening to book: the provider's film and cinema ids, the local date and start time ("HH:mm"), and the
/// point the showtimes were searched around (some providers require it on every request).</summary>
public sealed record BookingLinkQuery(
    string Country, string FilmId, string CinemaId, DateOnly Date, string Start, double Latitude, double Longitude);

/// <summary>Where to buy tickets: an https link the provider returned, or null when it has none.</summary>
public sealed record BookingLinkResult(string? Url, string ProviderName, DateTimeOffset CheckedAtUtc);

/// <summary>A film a cinema near the point is showing, as the provider lists it (most popular first).</summary>
public sealed record ProviderFilm(string FilmId, string? ImdbId, string Title);

/// <summary>Films showing at cinemas near a point, from the provider the registry picks for the country.</summary>
public sealed record NowShowingResult(
    string ProviderName,
    string? Attribution,
    bool IsTestData,
    IReadOnlyList<ProviderFilm> Films,
    DateTimeOffset RetrievedAtUtc);

/// <summary>
/// Movie showtimes and booking links from the live-data provider the registry picks for the country (spec v1.1 §5,
/// <c>IShowtimeProvider</c>). Returns null when no provider supplies the capability there; never simulates one.
/// Provider failures throw, so callers can offer Retry.
/// </summary>
public interface IShowtimeProvider
{
    Task<ShowtimeResult?> SearchAsync(ShowtimeQuery query, CancellationToken cancellationToken);

    /// <summary>Films showing near the point (the provider's own list, most popular first); null when unsupported.</summary>
    Task<NowShowingResult?> NowShowingAsync(string country, double latitude, double longitude, CancellationToken cancellationToken);

    Task<BookingLinkResult?> GetBookingLinkAsync(BookingLinkQuery query, CancellationToken cancellationToken);
}
