using System.Globalization;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Ingestion.ExternalServices.AirScraper;

/// <summary>
/// Reads Air Scraper's answers. The shapes are Skyscanner's own and change without notice, so everything is read
/// defensively: a field that is missing or of another type drops that fare or hotel, never the whole answer, and nothing
/// is filled in. Pure functions.
/// </summary>
internal static class AirScraperParser
{
    /// <summary>How many fares are kept from a search (there can be hundreds).</summary>
    public const int MaxFares = 5;

    public const int MaxHotels = 30;

    /// <summary>A place further than this from where we asked about is another place with the same name.</summary>
    private const double SamePlaceKm = 150;

    internal sealed record FlightsFound(IReadOnlyList<FlightFare> Fares, bool Complete, string? SessionId);

    internal sealed record HotelsFound(IReadOnlyList<HotelPrice> Hotels, string? PriceNote, bool Complete);

    /// <summary>The airport whose code matches exactly (a search for "GOI" also returns the city and other airports).</summary>
    public static AirportRef? Airport(JsonElement root, string code)
    {
        foreach (var item in Items(root, "data"))
        {
            if (item.TryGetProperty("navigation", out var navigation)
                && navigation.TryGetProperty("relevantFlightParams", out var p)
                && Text(p, "flightPlaceType") == "AIRPORT"
                && string.Equals(Text(p, "skyId"), code, StringComparison.OrdinalIgnoreCase)
                && Text(p, "skyId") is { } skyId && Text(p, "entityId") is { } entityId)
            {
                return new AirportRef(skyId, entityId);
            }
        }

        return null;
    }

    /// <summary>
    /// The cheapest fares, cheapest first (then fewer stops, then shorter). Fares arrive either as a list under
    /// <c>data.itineraries</c> or, from a continued search, under <c>data.itineraries.results</c>.
    /// </summary>
    public static FlightsFound Flights(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return new FlightsFound([], false, null);
        }

        var context = data.TryGetProperty("context", out var c) ? c : default;
        var complete = Text(context, "status") == "complete";
        var session = Text(context, "sessionId");
        var list = data.TryGetProperty("itineraries", out var itineraries)
            ? itineraries.ValueKind == JsonValueKind.Array ? itineraries.EnumerateArray()
            : itineraries.ValueKind == JsonValueKind.Object && itineraries.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array
                ? results.EnumerateArray()
                : default
            : default;

        var fares = new List<FlightFare>();
        foreach (var itinerary in list)
        {
            if (itinerary.ValueKind != JsonValueKind.Object
                || !itinerary.TryGetProperty("price", out var price) || Number(price, "raw") is not { } raw || raw <= 0
                || !itinerary.TryGetProperty("legs", out var legs) || legs.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var parsed = legs.EnumerateArray().Select(Leg).ToList();
            if (parsed.Count > 0 && parsed.All(l => l is not null))
            {
                fares.Add(new FlightFare(raw, [.. parsed.Select(l => l!)]));
            }
        }

        return new FlightsFound(
            [.. fares.OrderBy(f => f.Price).ThenBy(f => f.Legs.Sum(l => l.Stops)).ThenBy(f => f.Legs.Sum(l => l.Minutes)).Take(MaxFares)],
            complete, session);
    }

    private static FlightFareLeg? Leg(JsonElement leg)
    {
        if (leg.ValueKind != JsonValueKind.Object
            || !leg.TryGetProperty("origin", out var origin) || Text(origin, "displayCode") is not { } from
            || !leg.TryGetProperty("destination", out var destination) || Text(destination, "displayCode") is not { } to
            || Time(leg, "departure") is not { } departs || Time(leg, "arrival") is not { } arrives
            || Number(leg, "durationInMinutes") is not { } minutes || Number(leg, "stopCount") is not { } stops)
        {
            return null;
        }

        var airlines = leg.TryGetProperty("carriers", out var carriers)
            ? Items(carriers, "marketing").Select(a => Text(a, "name")).OfType<string>().Distinct().ToList()
            : [];
        return new FlightFareLeg(from, to, departs, arrives, (int)minutes, (int)stops, airlines);
    }

    /// <summary>
    /// The provider's best match for the name (its first answer) that is a place, not a single hotel, and lies near the
    /// point we asked about: another "Springfield" far away is skipped.
    /// </summary>
    public static HotelPlaceRef? HotelPlace(JsonElement root, double latitude, double longitude)
    {
        foreach (var item in Items(root, "data"))
        {
            if (Text(item, "entityId") is not { } id || string.Equals(Text(item, "entityType"), "hotel", StringComparison.OrdinalIgnoreCase)
                || Text(item, "location") is not { } location)
            {
                continue;
            }

            var parts = location.Split(',', StringSplitOptions.TrimEntries);
            if (parts.Length == 2
                && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var lng)
                && Km(latitude, longitude, lat, lng) <= SamePlaceKm)
            {
                return new HotelPlaceRef(id);
            }
        }

        return null;
    }

    /// <summary>Hotels with a nightly price, in the provider's order.</summary>
    public static HotelsFound Hotels(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return new HotelsFound([], null, false);
        }

        var complete = data.TryGetProperty("searchStatus", out var status) && Text(status, "status") is "COMPLETED" or "COMPLETE";
        var hotels = new List<HotelPrice>();
        foreach (var hotel in Items(data, "hotels"))
        {
            if (Text(hotel, "name") is not { Length: > 0 } name || Number(hotel, "rawPrice") is not { } perNight || perNight <= 0)
            {
                continue;
            }

            var rating = hotel.TryGetProperty("rating", out var r) && r.ValueKind == JsonValueKind.Object ? r : default;
            // Coordinates arrive as [longitude, latitude].
            var point = hotel.TryGetProperty("coordinates", out var xy) && xy.ValueKind == JsonValueKind.Array && xy.GetArrayLength() == 2
                        && xy[0].ValueKind == JsonValueKind.Number && xy[1].ValueKind == JsonValueKind.Number
                ? (Lat: xy[1].GetDouble(), Lng: xy[0].GetDouble())
                : ((double Lat, double Lng)?)null;
            hotels.Add(new HotelPrice(
                name,
                Number(hotel, "stars") is { } stars and >= 1 and <= 5 ? (int)stars : null,
                perNight,
                Number(rating, "value") is { } value and > 0 and <= 10 ? (double)value : null,
                Number(rating, "count") is { } count and > 0 ? (int)count : null,
                Text(hotel, "cheapestOfferPartnerName"),
                point?.Lat, point?.Lng));
            if (hotels.Count == MaxHotels)
            {
                break;
            }
        }

        return new HotelsFound(hotels, Text(data, "pricePolicy"), complete);
    }

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object)
            : [];

    private static string? Text(JsonElement parent, string name) =>
        parent.ValueKind == JsonValueKind.Object && parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    /// <summary>A number, whether sent as a number or as text ("9.4").</summary>
    private static decimal? Number(JsonElement parent, string name)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(name, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDecimal(out var n) => n,
            JsonValueKind.String when decimal.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) => n,
            _ => null,
        };
    }

    /// <summary>A local time as sent ("2027-01-15T11:25:00"): no zone, and none is added.</summary>
    private static DateTime? Time(JsonElement parent, string name) =>
        Text(parent, name) is { } text
        && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when)
            ? DateTime.SpecifyKind(when, DateTimeKind.Unspecified)
            : null;

    private static double Km(double lat1, double lng1, double lat2, double lng2)
    {
        const double radius = 6371;
        var dLat = (lat2 - lat1) * Math.PI / 180;
        var dLng = (lng2 - lng1) * Math.PI / 180;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) * Math.Sin(dLng / 2) * Math.Sin(dLng / 2);
        return 2 * radius * Math.Asin(Math.Sqrt(a));
    }
}
