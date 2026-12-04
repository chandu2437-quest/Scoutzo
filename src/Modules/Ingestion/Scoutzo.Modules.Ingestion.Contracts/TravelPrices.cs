namespace Scoutzo.Modules.Ingestion.Contracts;

/// <summary>Fares between two airports (IATA codes) for one adult in economy; a return trip when <see cref="Return"/> is set.</summary>
public sealed record FlightFareQuery(string Country, string FromAirport, string ToAirport, DateOnly Depart, DateOnly? Return, string Currency);

/// <summary>One direction of a fare. Times are local to each airport, as the provider reports them.</summary>
public sealed record FlightFareLeg(string From, string To, DateTime Departs, DateTime Arrives, int Minutes, int Stops, IReadOnlyList<string> Airlines);

/// <summary>A fare the provider found: the whole trip (every leg) for one adult. Never an estimate of ours.</summary>
public sealed record FlightFare(decimal Price, IReadOnlyList<FlightFareLeg> Legs);

/// <summary>The cheapest fares found, cheapest first, with when they were fetched: fares change by the hour.</summary>
/// <param name="Complete">False when the provider was still collecting fares, so cheaper ones may exist.</param>
public sealed record FlightFares(
    IReadOnlyList<FlightFare> Fares, string Currency, bool Complete, string ProviderName, string? Attribution, DateTimeOffset RetrievedAtUtc);

/// <summary>Nightly hotel prices around a point for a stay. <see cref="Place"/> is the area's name ("Goa"), never a person's address.</summary>
public sealed record HotelPriceQuery(
    string Country, string Place, double Latitude, double Longitude, DateOnly CheckIn, DateOnly CheckOut, int Adults, int Rooms, string Currency);

/// <summary>A hotel and the lowest nightly price the provider found for the stay.</summary>
/// <param name="Rating">Guest rating out of 10, when the provider gives one.</param>
/// <param name="Seller">The booking site offering that price, when named.</param>
public sealed record HotelPrice(
    string Name, int? Stars, decimal PerNight, double? Rating, int? Reviews, string? Seller, double? Latitude, double? Longitude);

/// <param name="PriceNote">The provider's own note on what the price includes, e.g. "Taxes and fees not included".</param>
/// <param name="Complete">False when the provider was still collecting prices.</param>
public sealed record HotelPrices(
    IReadOnlyList<HotelPrice> Hotels, string Currency, string? PriceNote, bool Complete, string ProviderName, string? Attribution, DateTimeOffset RetrievedAtUtc);

/// <summary>
/// Flight fares and hotel prices from the provider the registry picks for the country. Null when no provider covers the
/// country, or the provider can't answer right now (quota used up, no such airport): callers then show links out to the
/// booking sites and no price at all, never a guess.
/// </summary>
public interface ITravelPriceProvider
{
    Task<FlightFares?> FlightFaresAsync(FlightFareQuery query, CancellationToken cancellationToken);

    Task<HotelPrices?> HotelPricesAsync(HotelPriceQuery query, CancellationToken cancellationToken);
}
