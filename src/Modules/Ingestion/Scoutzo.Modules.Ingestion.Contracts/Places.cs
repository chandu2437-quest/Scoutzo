namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>Where and what to look for, e.g. "street food" near the viewer or in their city.</summary>
/// <param name="TextQuery">What to search for, e.g. "rooftop restaurant".</param>
/// <param name="City">Used when there are no coordinates: "street food in Hyderabad".</param>
/// <param name="Latitude">Only with the viewer's consent, for this request; never stored or logged.</param>
/// <param name="LanguageCode">BCP 47, e.g. "en".</param>
/// <param name="OpenNow">Only places the provider reports as open now.</param>
/// <param name="MinRating">Only places rated at least this (1–5).</param>
/// <param name="MaxPriceLevel">Only places at or below this price level (0 free … 4 very expensive).</param>
/// <param name="WithinRadiusOnly">
/// Around a point: only places inside the radius (the viewer chose the distance). Otherwise the radius is a preference
/// and nearby results beyond it may be returned.
/// </param>
public sealed record PlaceQuery(
    string TextQuery,
    string Country,
    string? City,
    double? Latitude,
    double? Longitude,
    int RadiusMeters,
    string LanguageCode,
    int Limit,
    bool OpenNow = false,
    double? MinRating = null,
    int? MaxPriceLevel = null,
    bool WithinRadiusOnly = false);

/// <summary>One page of a search. <paramref name="NextCursor"/> asks for the next page of the same query; null when there is none.</summary>
public sealed record PlacePage(IReadOnlyList<PlaceCandidate> Places, string? NextCursor);

/// <summary>A provider photo reference. The image itself is fetched through <see cref="IPlacesProvider.GetPhotoUriAsync"/>.</summary>
/// <param name="Name">The provider's photo resource name, e.g. "places/ChIJ…/photos/Aap…".</param>
/// <param name="AuthorName">Who took it; must be shown with the photo.</param>
public sealed record PlacePhoto(string Name, string? AuthorName, string? AuthorUrl);

/// <summary>Whether a place is open now, as the provider reported it. Unknown is never shown as open.</summary>
public enum AvailabilityStatus
{
    Unknown,
    Open,
    Closed,
}

/// <summary>Whether the provider lists a place as trading, or closed for now or for good. Unknown is never shown as either.</summary>
public enum PlaceBusinessStatus
{
    Unknown,
    Operational,
    ClosedTemporarily,
    ClosedPermanently,
}

/// <summary>A review shown with its author's credit, as the provider's terms require.</summary>
public sealed record PlaceReview(
    double? Rating,
    string Text,
    string? AuthorName,
    string? AuthorUrl,
    string? RelativeTime);

/// <summary>
/// A place normalised from a licensed provider. Every field comes from the provider, with its source and retrieval time;
/// nothing is filled in or guessed by Scoutzo. Content is used per request, not stored (provider caching terms).
/// </summary>
/// <param name="Category">The provider's display type, e.g. "South Indian Restaurant" or "Ice Cream Shop".</param>
/// <param name="PriceLevel">0 (free) to 4 (very expensive), as the provider rates it.</param>
/// <param name="WeekdayHours">Opening hours per weekday as the provider words them, Monday first.</param>
/// <param name="Summary">The provider's short editorial description, if it has one.</param>
/// <param name="Highlights">Provider-reported features, e.g. "Takes reservations", "Outdoor seating", "Live music".</param>
/// <param name="PriceRange">The provider's price range per person, when it reports one.</param>
public sealed record PlaceCandidate(
    string ProviderId,
    string ExternalId,
    string Name,
    string? Category,
    string? Address,
    double? Latitude,
    double? Longitude,
    double? Rating,
    int? RatingCount,
    int? PriceLevel,
    AvailabilityStatus AvailabilityStatus,
    IReadOnlyList<string> WeekdayHours,
    string? Summary,
    IReadOnlyList<string> Highlights,
    IReadOnlyList<PlaceReview> Reviews,
    string SourceUrl,
    string? WebsiteUrl,
    DateTimeOffset RetrievedAtUtc,
    PlacePhoto? Photo = null,
    IReadOnlyList<OpeningPeriod>? Periods = null,
    PlaceBusinessStatus BusinessStatus = PlaceBusinessStatus.Unknown,
    PlacePriceRange? PriceRange = null);

/// <summary>
/// One opening span in the place's local time, as the provider reports its regular hours. Days: 0 = Sunday … 6 = Saturday.
/// A span past midnight closes on the next day; no close means open around the clock.
/// </summary>
public sealed record OpeningPeriod(int OpenDay, string OpenTime, int? CloseDay, string? CloseTime);

/// <summary>A group of provider-reported features, e.g. ("Serves", ["Dinner", "Dessert"]). Only features reported as true.</summary>
public sealed record PlaceFeatureGroup(string Name, IReadOnlyList<string> Items);

/// <summary>A provider's price range per person, e.g. 400–800 INR.</summary>
public sealed record PlacePriceRange(decimal? Min, decimal? Max, string Currency);

/// <summary>A summary written by the provider's AI, shown only with its own disclosure text.</summary>
public sealed record ProviderAiSummary(string Text, string? Disclosure);

/// <summary>The richer, costlier details of one place, fetched only when the viewer opens it.</summary>
/// <param name="Summary">The provider's short editorial description.</param>
/// <param name="Overview">The provider's AI overview of the place, if it has one.</param>
/// <param name="ReviewSummary">The provider's AI summary of its reviews, if it has one.</param>
/// <param name="Features">Grouped, provider-reported features (serves, vibe, service, parking, payments, accessibility…).</param>
/// <param name="NextOpensAt">Place-local "HH:mm" when it next opens (while closed).</param>
/// <param name="NextClosesAt">Place-local "HH:mm" when it next closes (while open).</param>
public sealed record PlaceExtras(
    string? Summary,
    ProviderAiSummary? Overview,
    ProviderAiSummary? ReviewSummary,
    IReadOnlyList<PlaceFeatureGroup> Features,
    IReadOnlyList<PlaceReview> Reviews,
    PlacePriceRange? PriceRange,
    string? Phone,
    string? NextOpensAt,
    string? NextClosesAt);

/// <summary>
/// A city as the places provider knows it: its id (Google's place id, which may be kept), name and centre. Used to search
/// around a city when the viewer hasn't shared a position.
/// </summary>
public sealed record PlaceCity(string ExternalId, string Name, double Latitude, double Longitude);

/// <summary>Whether a places provider is configured, and its display name for attribution (e.g. "Google Maps").</summary>
public sealed record PlacesProviderStatus(bool IsConfigured, string? ProviderName);

/// <summary>
/// Places from a licensed provider (plan v3 §6). Without configuration <see cref="GetStatusAsync"/> reports
/// IsConfigured = false and nothing is returned, so the UI says so instead of showing invented venues.
/// </summary>
public interface IPlacesProvider
{
    Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken);

    /// <summary>
    /// A search that can be continued: the first page with no cursor, then the page a <see cref="PlacePage.NextCursor"/>
    /// points to, with the same query. Each page is one billed provider request, so ask for the next only when the viewer does.
    /// </summary>
    Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken);

    /// <summary>
    /// Reviews, description and features for one place (by <see cref="PlaceCandidate.ExternalId"/>). Searches leave these
    /// out because they are billed at a higher tier; fetch them only on demand. Null when unknown.
    /// </summary>
    Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken);

    /// <summary>
    /// The basic, live facts for one place by id (name, type, rating, price, location, open now): the same fields as a search
    /// result, for places we keep only the id of. Null when unknown.
    /// </summary>
    Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken);

    /// <summary>The city (a locality) for "Lewisville, Texas, US"; null when unknown or not configured. Billed at a lower tier than searches.</summary>
    Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken);

    /// <summary>A short-lived image URL for a photo returned by <see cref="SearchAsync"/>; null when unknown or unavailable.</summary>
    Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken);
}
