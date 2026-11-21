namespace Scoutzo.Modules.Discovery.BusinessObjects;

public enum HomePlacesKind
{
    Food,
    Activity,
}

/// <param name="Kind">food: somewhere to eat for this time of day; activity: something to do.</param>
/// <param name="City">Used when the viewer hasn't shared a position.</param>
/// <param name="Latitude">The viewer's position, shared for this request only. Rounded, never stored or logged.</param>
/// <param name="TimeZone">IANA id from the browser; otherwise a per-country guess (and the response says so).</param>
public sealed record HomePlacesRequest(
    HomePlacesKind? Kind,
    string? Country,
    string? City,
    double? Latitude,
    double? Longitude,
    string? TimeZone);

/// <param name="Title">The row's heading, e.g. "South Indian lunch near you".</param>
/// <param name="Query">What was searched, e.g. "lunch South Indian restaurant".</param>
/// <param name="Reasons">Why these, in plain words (time of day, a recent search, an interest). Only facts we have.</param>
/// <param name="Tag">One or two words for the heading: "For you" (from the viewer's searches, ideas or favourites) or "Top rated" (best rated nearby first).</param>
public sealed record HomePlacesResponse(
    bool Available,
    string? Provider,
    string Title,
    string? Query,
    string? Near,
    IReadOnlyList<NearbyPlace> Places,
    IReadOnlyList<string> Reasons,
    string? Note,
    string Tag = "Top rated");

/// <summary>What one search for a home row will look for.</summary>
/// <param name="Noun">For the heading: "lunch", "Museums and galleries".</param>
/// <param name="Personal">From the viewer's own signals (a search, an idea, a favourite), not just the hour.</param>
public sealed record HomeSearch(string Noun, string Phrase, string Reason, bool Personal = false);
