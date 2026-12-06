using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.Repositories;

namespace Scoutzo.Modules.Travel.Managers;

/// <summary>
/// Flight fares and hotel prices for a trip, from the licensed-or-flagged price provider (<see cref="ITravelPriceProvider"/>).
/// Asked for only when a traveller taps for them: every search is a billed provider request. Prices are the provider's,
/// passed through with their source and time; nothing here estimates, converts or totals a price, and nothing is stored.
/// </summary>
internal sealed partial class TripPricesManager(
    ITravelPriceProvider prices,
    IDestinationsRepository destinations,
    IOptions<TravelOptions> options,
    TimeProvider clock)
{
    /// <summary>Airlines sell seats about eleven months ahead.</summary>
    public const int MaxDaysAhead = 330;

    public const int MaxNights = 30;

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex AirportCode();

    public Dictionary<string, string[]> Validate(TripFaresQuery q)
    {
        var errors = new Dictionary<string, string[]>();
        if (!options.Value.Countries.ContainsKey(q.Country))
        {
            errors["country"] = [$"Trips aren't available in '{q.Country}' yet."];
            return errors;
        }

        if (!AirportCode().IsMatch(q.From))
        {
            errors["from"] = ["from must be a three-letter airport code, e.g. HYD."];
        }

        if (!AirportCode().IsMatch(q.To) || q.To == q.From)
        {
            errors["to"] = ["to must be a three-letter airport code different from from."];
        }

        var today = Today();
        if (q.Depart is not { } depart || depart < today || depart > today.AddDays(MaxDaysAhead))
        {
            errors["depart"] = [$"depart must be a date from today up to {MaxDaysAhead} days ahead."];
        }
        else if (q.Return is { } back && (back < depart || back > depart.AddDays(MaxNights)))
        {
            errors["return"] = [$"return must be on or after depart, at most {MaxNights} days later."];
        }

        return errors;
    }

    public async Task<TripFares> FaresAsync(TripFaresQuery q, CancellationToken ct) =>
        new(await prices.FlightFaresAsync(
            new FlightFareQuery(q.Country, q.From, q.To, q.Depart!.Value, q.Return == q.Depart ? null : q.Return, options.Value.Countries[q.Country].Currency), ct));

    public async Task<Dictionary<string, string[]>> ValidateAsync(TripStayPricesQuery q, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (!options.Value.Countries.ContainsKey(q.Country))
        {
            errors["country"] = [$"Trips aren't available in '{q.Country}' yet."];
            return errors;
        }

        if (q.People is < 1 or > TripsManager.MaxPeople)
        {
            errors["people"] = [$"people must be between 1 and {TripsManager.MaxPeople}."];
        }

        var today = Today();
        if (q.CheckIn is not { } checkIn || checkIn < today || checkIn > today.AddDays(MaxDaysAhead))
        {
            errors["checkIn"] = [$"checkIn must be a date from today up to {MaxDaysAhead} days ahead."];
        }
        else if (q.CheckOut is not { } checkOut || checkOut <= checkIn || checkOut > checkIn.AddDays(MaxNights))
        {
            errors["checkOut"] = [$"checkOut must be after checkIn, at most {MaxNights} nights later."];
        }

        if (errors.Count == 0 && (await destinations.ListAsync(q.Country, ct)).All(d => d.Slug != q.Destination))
        {
            errors["destination"] = ["Unknown destination. Use a slug from GET /api/trips/destinations."];
        }

        return errors;
    }

    public async Task<TripStayPrices> StayPricesAsync(TripStayPricesQuery q, CancellationToken ct)
    {
        var destination = (await destinations.ListAsync(q.Country, ct)).First(d => d.Slug == q.Destination);
        // Two to a room, as the booking links assume. The provider prices the cheapest rooms for that party.
        var rooms = (q.People + 1) / 2;
        var answer = await prices.HotelPricesAsync(
            new HotelPriceQuery(q.Country, destination.Name, destination.Latitude, destination.Longitude, q.CheckIn!.Value, q.CheckOut!.Value,
                q.People, rooms, options.Value.Countries[q.Country].Currency), ct);
        return new TripStayPrices(answer, q.CheckOut.Value.DayNumber - q.CheckIn.Value.DayNumber, q.People, rooms);
    }

    /// <summary>Yesterday in UTC counts as today: it still is, somewhere the traveller may be.</summary>
    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddDays(-1);
}
