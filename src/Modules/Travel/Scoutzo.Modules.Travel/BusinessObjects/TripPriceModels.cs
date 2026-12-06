using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Modules.Travel.BusinessObjects;

/// <summary>Fares between two airports (IATA codes) for a trip's dates. <see cref="Return"/> null = one way.</summary>
internal sealed record TripFaresQuery(string Country, string From, string To, DateOnly? Depart, DateOnly? Return);

/// <summary>Hotel prices in a catalogue destination for a stay.</summary>
internal sealed record TripStayPricesQuery(string Country, string Destination, DateOnly? CheckIn, DateOnly? CheckOut, int People);

/// <summary>
/// What the price provider found. <see cref="Answer"/> null = no prices to show (no provider for the country, its
/// allowance is used up, or it failed): the page keeps its links out and shows no price, never a guess.
/// </summary>
internal sealed record TripFares(FlightFares? Answer);

/// <param name="Nights">The stay the prices are for.</param>
internal sealed record TripStayPrices(HotelPrices? Answer, int Nights, int Adults, int Rooms);
