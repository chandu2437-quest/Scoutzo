using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.AirScraper;

namespace Scoutzo.Api.Tests;

/// <summary>
/// Trip prices (flight fares, hotel prices) from Air Scraper: read from saved answers, never called for real here.
/// The provider bills every request against a small allowance, so the tests count requests too.
/// </summary>
public sealed class TripPricesTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    private static readonly DateOnly Depart = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(40);

    private static JsonElement Fixture(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "AirScraper", $"{name}.json"))).RootElement;

    // ---- reading the provider's answers ----

    [Fact]
    public void An_airport_is_matched_by_its_exact_code_not_the_city_or_a_namesake()
    {
        Assert.Equal(new AirportRef("GOI", "95790306"), AirScraperParser.Airport(Fixture("airport"), "GOI"));
        Assert.Equal(new AirportRef("GOX", "213260973"), AirScraperParser.Airport(Fixture("airport"), "gox"));
        Assert.Null(AirScraperParser.Airport(Fixture("airport"), "HYD"));
    }

    [Fact]
    public void An_unfinished_empty_flight_search_says_so_and_gives_its_session()
    {
        var found = AirScraperParser.Flights(Fixture("flights-incomplete"));

        Assert.Empty(found.Fares);
        Assert.False(found.Complete);
        Assert.Equal("session-1", found.SessionId);
    }

    [Fact]
    public void Fares_come_cheapest_first_then_fewer_stops_with_local_times_and_airlines()
    {
        var found = AirScraperParser.Flights(Fixture("flights-complete"));

        Assert.True(found.Complete);
        Assert.Equal(AirScraperParser.MaxFares, found.Fares.Count);
        Assert.Equal([18308m, 18308m, 18308m, 21132m, 21132m], found.Fares.Select(f => f.Price));
        var first = found.Fares[0];
        Assert.Equal(2, first.Legs.Count);
        Assert.Equal(("HYD", "GOI"), (first.Legs[0].From, first.Legs[0].To));
        Assert.Equal(("GOI", "HYD"), (first.Legs[1].From, first.Legs[1].To));
        Assert.Equal(0, first.Legs[0].Stops);
        Assert.Equal(new DateOnly(2027, 1, 15), DateOnly.FromDateTime(first.Legs[0].Departs));
        Assert.Equal(DateTimeKind.Unspecified, first.Legs[0].Departs.Kind);
        Assert.Equal(first.Legs[0].Minutes, (int)(first.Legs[0].Arrives - first.Legs[0].Departs).TotalMinutes);
        Assert.NotEmpty(first.Legs[0].Airlines);
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "data": [] }""")]
    [InlineData("""{ "data": { "itineraries": [ { "price": { "raw": 0 }, "legs": [] }, { "price": "free" }, 7 ] } }""")]
    public void A_malformed_flight_answer_gives_no_fares_rather_than_an_error(string json)
    {
        Assert.Empty(AirScraperParser.Flights(JsonDocument.Parse(json).RootElement).Fares);
    }

    [Fact]
    public void The_hotel_place_is_the_best_name_match_near_the_point_asked_about()
    {
        Assert.Equal(new HotelPlaceRef("44292308"), AirScraperParser.HotelPlace(Fixture("hotel-place"), 15.491, 73.828));
        // The same name on the other side of the world is not this place.
        Assert.Null(AirScraperParser.HotelPlace(Fixture("hotel-place"), 44.41, 8.93));
    }

    [Fact]
    public void Hotels_carry_the_nightly_price_rating_seller_and_position()
    {
        var found = AirScraperParser.Hotels(Fixture("hotels"));

        Assert.Equal(5, found.Hotels.Count);
        Assert.False(found.Complete); // the saved answer was 93% collected
        Assert.Equal("Taxes and fees not included", found.PriceNote);
        var itc = found.Hotels[0];
        Assert.StartsWith("ITC Grand Goa", itc.Name, StringComparison.Ordinal);
        Assert.Equal(35000m, itc.PerNight);
        Assert.Equal(5, itc.Stars);
        Assert.Equal(9.4, itc.Rating);
        Assert.Equal(13074, itc.Reviews);
        Assert.Equal("Booking.com", itc.Seller);
        Assert.InRange(itc.Latitude!.Value, 15.3, 15.4);
        Assert.InRange(itc.Longitude!.Value, 73.8, 73.95);
    }

    // ---- spending requests ----

    private sealed class Recorded(Func<string, (HttpStatusCode Status, string Body, int? Remaining)> answer) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.PathAndQuery;
            Paths.Add(path);
            var (status, body, remaining) = answer(path);
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
            if (remaining is { } left)
            {
                response.Headers.Add("x-ratelimit-requests-remaining", left.ToString(System.Globalization.CultureInfo.InvariantCulture));
                response.Headers.Add("x-ratelimit-requests-reset", "600");
            }

            return Task.FromResult(response);
        }
    }

    private static string Saved(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "AirScraper", $"{name}.json"));

    private static (HttpStatusCode, string, int?) Answer(string path, int? remaining = 10) => path switch
    {
        _ when path.Contains("searchAirport", StringComparison.Ordinal) => (HttpStatusCode.OK,
            // Every airport lookup answers with its own code, so HYD and GOI both resolve.
            Saved("airport").Replace("\"GOX\"", path.Contains("query=HYD", StringComparison.Ordinal) ? "\"HYD\"" : "\"GOX\"", StringComparison.Ordinal), remaining),
        _ when path.Contains("searchFlights", StringComparison.Ordinal) => (HttpStatusCode.OK, Saved("flights-incomplete"), remaining),
        _ when path.Contains("searchIncomplete", StringComparison.Ordinal) => (HttpStatusCode.OK, Saved("flights-complete"), remaining),
        _ when path.Contains("searchDestinationOrHotel", StringComparison.Ordinal) => (HttpStatusCode.OK, Saved("hotel-place"), remaining),
        _ when path.Contains("searchHotels", StringComparison.Ordinal) => (HttpStatusCode.OK, Saved("hotels"), remaining),
        _ => (HttpStatusCode.NotFound, "{}", remaining),
    };

    private static AirScraperClient Client(Recorded handler)
    {
        var memory = new MemoryCache(new MemoryCacheOptions());
        return new AirScraperClient(
            new HttpClient(handler),
            Options.Create(new AirScraperOptions { ApiKey = "test-key" }),
            memory,
            new DurableCache(memory, TimeProvider.System, NullLogger<DurableCache>.Instance),
            TimeProvider.System,
            NullLogger<AirScraperClient>.Instance);
    }

    private static FlightFareQuery Flight(string to = "GOI") => new("IN", "HYD", to, new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 18), "INR");

    private static HotelPriceQuery Stay() => new("IN", "Goa", 15.491, 73.828, new DateOnly(2027, 1, 15), new DateOnly(2027, 1, 18), 2, 1, "INR");

    [Fact]
    public async Task A_fare_search_looks_up_each_airport_once_continues_an_unfinished_search_and_is_then_reused()
    {
        var handler = new Recorded(p => Answer(p));
        var client = Client(handler);

        var fares = await client.FlightFaresAsync(Flight(), default);

        Assert.NotNull(fares);
        Assert.Equal(18308m, fares.Fares[0].Price);
        Assert.Equal("INR", fares.Currency);
        Assert.True(fares.Complete);
        Assert.Contains("Skyscanner", fares.ProviderName, StringComparison.Ordinal);
        Assert.Equal(4, handler.Paths.Count); // two airports, the search, one continuation
        Assert.Contains(handler.Paths, p => p.Contains("adults=1", StringComparison.Ordinal) && p.Contains("returnDate=2027-01-18", StringComparison.Ordinal));
        Assert.Contains(handler.Paths, p => p.Contains("searchIncomplete?sessionId=session-1", StringComparison.Ordinal));

        // The same search again costs nothing; another date reuses the airports.
        await client.FlightFaresAsync(Flight(), default);
        Assert.Equal(4, handler.Paths.Count);
        await client.FlightFaresAsync(Flight() with { Depart = new DateOnly(2027, 1, 16) }, default);
        Assert.Equal(6, handler.Paths.Count);
    }

    [Fact]
    public async Task An_unknown_airport_gives_no_answer_and_no_search()
    {
        var handler = new Recorded(p => p.Contains("query=ZZZ", StringComparison.Ordinal) ? (HttpStatusCode.OK, """{ "status": true, "data": [] }""", 10) : Answer(p));

        Assert.Null(await Client(handler).FlightFaresAsync(Flight("ZZZ"), default));
        Assert.DoesNotContain(handler.Paths, p => p.Contains("searchFlights", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Hotel_prices_cost_a_place_lookup_once_and_one_search()
    {
        var handler = new Recorded(p => Answer(p));
        var client = Client(handler);

        var prices = await client.HotelPricesAsync(Stay(), default);

        Assert.NotNull(prices);
        Assert.Equal(5, prices.Hotels.Count);
        Assert.Equal("Taxes and fees not included", prices.PriceNote);
        Assert.Equal(2, handler.Paths.Count);
        Assert.Contains(handler.Paths, p => p.Contains("entityId=44292308", StringComparison.Ordinal) && p.Contains("checkin=2027-01-15", StringComparison.Ordinal) && p.Contains("adults=2&rooms=1", StringComparison.Ordinal));

        await client.HotelPricesAsync(Stay(), default);
        Assert.Equal(2, handler.Paths.Count);
        await client.HotelPricesAsync(Stay() with { CheckOut = new DateOnly(2027, 1, 19) }, default);
        Assert.Equal(3, handler.Paths.Count);
    }

    [Fact]
    public async Task Once_the_allowance_is_used_up_nothing_more_is_asked()
    {
        var handler = new Recorded(p => Answer(p, remaining: 0));
        var client = Client(handler);

        // The answer that used the last request is still read; the next lookup is not made.
        Assert.Null(await client.FlightFaresAsync(Flight(), default));
        Assert.Single(handler.Paths);
        Assert.Null(await client.HotelPricesAsync(Stay(), default));
        Assert.Single(handler.Paths);
    }

    [Fact]
    public async Task A_refused_search_is_no_answer_and_is_not_kept()
    {
        var refused = """{ "status": false, "message": { "code": 400, "message": "Invalid channel" } }""";
        var handler = new Recorded(p => p.Contains("searchHotels", StringComparison.Ordinal) ? (HttpStatusCode.OK, refused, 10) : Answer(p));
        var client = Client(handler);

        Assert.Null(await client.HotelPricesAsync(Stay(), default));
        Assert.Null(await client.HotelPricesAsync(Stay(), default));
        Assert.Equal(3, handler.Paths.Count); // the place is remembered; the search is tried again
    }

    // ---- the endpoints ----

    private sealed class FakePrices(FlightFares? fares, HotelPrices? hotels) : ITravelPriceProvider
    {
        public List<object> Asked { get; } = [];

        public Task<FlightFares?> FlightFaresAsync(FlightFareQuery query, CancellationToken cancellationToken)
        {
            Asked.Add(query);
            return Task.FromResult(fares);
        }

        public Task<HotelPrices?> HotelPricesAsync(HotelPriceQuery query, CancellationToken cancellationToken)
        {
            Asked.Add(query);
            return Task.FromResult(hotels);
        }
    }

    private HttpClient Api(ITravelPriceProvider? prices = null)
    {
        var client = (prices is null ? factory : factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped(_ => prices)))).CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    [Fact]
    public async Task Without_a_price_provider_fares_and_stay_prices_say_unavailable_and_show_nothing()
    {
        var client = Api();

        var fares = await client.PostAsJsonAsync("/api/trips/fares", new { country = "IN", from = "HYD", to = "GOI", depart = Depart, @return = Depart.AddDays(3) });
        Assert.Equal(HttpStatusCode.OK, fares.StatusCode);
        var body = await fares.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("available").GetBoolean());
        Assert.Empty(body.GetProperty("fares").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("provider").ValueKind);

        var stay = await client.PostAsJsonAsync("/api/trips/stay-prices", new { country = "IN", destination = "goa", checkIn = Depart, checkOut = Depart.AddDays(3), people = 2 });
        Assert.Equal(HttpStatusCode.OK, stay.StatusCode);
        body = await stay.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("available").GetBoolean());
        Assert.Empty(body.GetProperty("hotels").EnumerateArray());
    }

    [Fact]
    public async Task Fares_are_passed_through_per_adult_with_their_source_and_time()
    {
        var at = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        var leg = new FlightFareLeg("HYD", "GOI", new DateTime(2027, 1, 15, 11, 25, 0), new DateTime(2027, 1, 15, 12, 35, 0), 70, 0, ["IndiGo"]);
        var prices = new FakePrices(new FlightFares([new FlightFare(9154m, [leg])], "INR", true, "Test fares", "As found", at), null);

        var response = await Api(prices).PostAsJsonAsync("/api/trips/fares", new { country = "in", from = "hyd", to = "goi", depart = Depart, @return = Depart });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(body.GetProperty("available").GetBoolean());
        Assert.Equal("perAdult", body.GetProperty("basis").GetString());
        Assert.Equal("INR", body.GetProperty("currency").GetString());
        Assert.Equal("Test fares", body.GetProperty("provider").GetString());
        Assert.Equal(at, body.GetProperty("retrievedAt").GetDateTimeOffset());
        var fare = body.GetProperty("fares")[0];
        Assert.Equal(9154m, fare.GetProperty("price").GetDecimal());
        Assert.Equal("IndiGo", fare.GetProperty("legs")[0].GetProperty("airlines")[0].GetString());
        // Codes are normalised, the currency is the country's, and a same-day return is asked as one way.
        Assert.Equal(new FlightFareQuery("IN", "HYD", "GOI", Depart, null, "INR"), Assert.Single(prices.Asked));
    }

    [Fact]
    public async Task Stay_prices_are_asked_for_the_catalogue_destination_two_to_a_room()
    {
        var hotel = new HotelPrice("Sea View", 4, 5200m, 8.6, 310, "Booking.com", 15.5, 73.8);
        var prices = new FakePrices(null, new HotelPrices([hotel], "INR", "Taxes and fees not included", true, "Test prices", null, DateTimeOffset.UtcNow));

        var response = await Api(prices).PostAsJsonAsync("/api/trips/stay-prices",
            new { country = "IN", destination = "goa", checkIn = Depart, checkOut = Depart.AddDays(3), people = 5 });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(body.GetProperty("available").GetBoolean());
        Assert.Equal(3, body.GetProperty("nights").GetInt32());
        Assert.Equal(3, body.GetProperty("rooms").GetInt32());
        Assert.Equal(5200m, body.GetProperty("hotels")[0].GetProperty("perNight").GetDecimal());
        Assert.Equal("Taxes and fees not included", body.GetProperty("priceNote").GetString());
        var asked = Assert.IsType<HotelPriceQuery>(Assert.Single(prices.Asked));
        Assert.Equal(("Goa", 5, 3, "INR"), (asked.Place, asked.Adults, asked.Rooms, asked.Currency));
    }

    [Theory]
    [InlineData("""{ "country": "FR", "from": "CDG", "to": "NCE", "depart": "2099-01-01" }""")]
    [InlineData("""{ "country": "IN", "from": "Hyderabad", "to": "GOI", "depart": "2099-01-01" }""")]
    [InlineData("""{ "country": "IN", "from": "HYD", "to": "HYD", "depart": "2099-01-01" }""")]
    [InlineData("""{ "country": "IN", "from": "HYD", "to": "GOI" }""")]
    [InlineData("""{ "country": "IN", "from": "HYD", "to": "GOI", "depart": "2020-01-01" }""")]
    [InlineData("""{ "country": "IN", "from": "HYD", "to": "GOI", "depart": "2099-01-01" }""")]
    public async Task Fares_reject_bad_requests_before_any_provider_call(string json)
    {
        var prices = new FakePrices(null, null);

        var response = await Api(prices).PostAsync("/api/trips/fares", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(prices.Asked);
    }

    [Fact]
    public async Task Stay_prices_reject_unknown_destinations_and_bad_dates_before_any_provider_call()
    {
        var prices = new FakePrices(null, null);
        var client = Api(prices);

        foreach (var body in new object[]
                 {
                     new { country = "IN", destination = "atlantis", checkIn = Depart, checkOut = Depart.AddDays(2), people = 2 },
                     new { country = "IN", destination = "goa", checkIn = Depart, checkOut = Depart, people = 2 },
                     new { country = "IN", destination = "goa", checkIn = Depart, checkOut = Depart.AddDays(60), people = 2 },
                     new { country = "IN", destination = "goa", checkIn = Depart, checkOut = Depart.AddDays(2), people = 0 },
                 })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/trips/stay-prices", body)).StatusCode);
        }

        Assert.Empty(prices.Asked);
    }
}
