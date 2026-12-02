using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.Modules.Ingestion.Contracts;

namespace Scoutzo.Api.Tests;

/// <summary>
/// Spec V3 §6 and acceptance test F: a multi-day itinerary has the journey out and back, the nights, meals, things to
/// see, the hops between them and a full cost breakdown in which a missing price is never zero. Places are only put
/// where their published hours cover the slot, and the traveller's own picks are never moved.
/// </summary>
public sealed class ItineraryTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    /// <summary>A Saturday at least a week ahead.</summary>
    private static readonly DateOnly Saturday = NextSaturday();

    private static DateOnly NextSaturday()
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(7);
        while (date.DayOfWeek != DayOfWeek.Saturday)
        {
            date = date.AddDays(1);
        }

        return date;
    }

    private HttpClient Client(IPlacesProvider? places, IRoutingProvider? routing = null)
    {
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            if (places is not null)
            {
                s.AddScoped(_ => places);
            }

            if (routing is not null)
            {
                s.AddScoped(_ => routing);
            }
        })).CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static object Trip(string destination = "austin", int days = 4, string mode = "drive", string origin = "Dallas", decimal? budget = null) => new
    {
        country = "US",
        origin = new { city = origin },
        destination,
        days,
        people = 2,
        mode,
        startDate = Saturday.ToString("yyyy-MM-dd"),
        budget = budget is null ? null : new { amount = budget.Value },
    };

    private static async Task<JsonElement> PlanAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/trips/itinerary", body);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static List<JsonElement> Items(JsonElement itinerary, int? day = null) =>
        [.. itinerary.GetProperty("days").EnumerateArray()
            .Where(d => day is null || d.GetProperty("day").GetInt32() == day)
            .SelectMany(d => d.GetProperty("items").EnumerateArray())];

    private static JsonElement Item(JsonElement itinerary, string slot) => Items(itinerary).Single(i => i.GetProperty("slot").GetString() == slot);

    private static string? PlaceId(JsonElement item) =>
        item.GetProperty("place").ValueKind == JsonValueKind.Null ? null : item.GetProperty("place").GetProperty("placeId").GetString();

    private static DateTime Time(JsonElement item, string name) => item.GetProperty(name).GetDateTime();

    private static readonly RouteEstimate Road = new(322_000, 190 * 60, null, false, "Fake Roads", DateTimeOffset.UtcNow);

    [Fact]
    public async Task A_four_day_road_trip_has_the_journeys_three_nights_meals_sights_and_every_cost_line()
    {
        var trip = await PlanAsync(Client(new AustinPlaces(), new RoutingWeatherTests.FakeRouting(Road)), new { trip = Trip() });

        Assert.Equal(4, trip.GetProperty("days").GetArrayLength());
        Assert.Equal(Saturday.ToString("yyyy-MM-dd"), trip.GetProperty("startDate").GetString());
        Assert.False(trip.GetProperty("startDateAssumed").GetBoolean());
        Assert.Equal("Fake Roads", trip.GetProperty("travel").GetProperty("routeProvider").GetString());
        Assert.False(trip.GetProperty("travel").GetProperty("isEstimate").GetBoolean());

        // Out: leaves at 8, 3 h 10 of road plus one 15-minute break. Back: the same length, after the last stop.
        var start = Saturday.ToDateTime(new TimeOnly(8, 0));
        var wayOut = Item(trip, "d1-out");
        Assert.Equal("Drive to Austin", wayOut.GetProperty("title").GetString());
        Assert.Equal((start, start.AddMinutes(205)), (Time(wayOut, "start"), Time(wayOut, "end")));
        Assert.Contains("Fake Roads route", wayOut.GetProperty("note").GetString());
        var home = Item(trip, "d4-home");
        Assert.Equal("Drive home to Dallas", home.GetProperty("title").GetString());
        Assert.Equal(205, (Time(home, "end") - Time(home, "start")).TotalMinutes);
        Assert.Equal(home.GetProperty("slot").GetString(), Items(trip, 4)[^1].GetProperty("slot").GetString());

        // Three nights at one stay: checked in on day 1, out on day 4.
        Assert.Equal("hotel-1", trip.GetProperty("stay").GetProperty("placeId").GetString());
        Assert.Equal("hotel-1", PlaceId(Item(trip, "d1-checkin")));
        Assert.Equal("hotel-1", PlaceId(Item(trip, "d4-checkout")));
        Assert.True(Time(Item(trip, "d1-checkin"), "start") >= Saturday.ToDateTime(new TimeOnly(15, 0)));
        Assert.Equal(2, trip.GetProperty("stayOptions").GetArrayLength());

        // Full days: breakfast, a morning, lunch, an afternoon, dinner; each with a real place and in time order.
        foreach (var day in new[] { 2, 3 })
        {
            var items = Items(trip, day);
            Assert.Equal(["breakfast", "morning", "lunch", "afternoon", "free", "dinner"], items.Select(i => i.GetProperty("slot").GetString()![3..]));
            Assert.All(items.Where(i => i.GetProperty("kind").GetString() != "free"), i => Assert.NotNull(PlaceId(i)));
            Assert.Equal(items.Select(i => Time(i, "start")).Order(), items.Select(i => Time(i, "start")));
            Assert.All(items.Zip(items.Skip(1)), pair => Assert.True(Time(pair.First, "end") <= Time(pair.Second, "start")));
        }

        Assert.Contains(Items(trip, 1), i => i.GetProperty("slot").GetString() == "d1-dinner");
        Assert.Contains(Items(trip, 1), i => i.GetProperty("slot").GetString() == "d1-lunch");

        // No place twice, and every hop from a known stop is a labelled estimate.
        var placed = Items(trip).Where(i => i.GetProperty("kind").GetString() is "meal" or "activity").Select(PlaceId).ToList();
        Assert.Equal(placed.Count, placed.Distinct().Count());
        var legs = Items(trip).Where(i => i.GetProperty("leg").ValueKind != JsonValueKind.Null).Select(i => i.GetProperty("leg")).ToList();
        Assert.True(legs.Count >= 8);
        Assert.All(legs, l => Assert.Equal("estimate", l.GetProperty("source").GetString()));

        // The breakdown: fuel estimated, meals from published ranges, the rest not priced; nothing is zero.
        var costs = trip.GetProperty("costs").EnumerateArray().ToDictionary(c => c.GetProperty("component").GetString()!);
        Assert.Equal(["fuel", "stay", "food", "activities", "tolls"], costs.Keys);
        Assert.Equal("estimate", costs["fuel"].GetProperty("status").GetString());
        Assert.True(costs["fuel"].GetProperty("low").GetDecimal() > 0);
        Assert.Equal("provider", costs["food"].GetProperty("status").GetString());
        foreach (var name in new[] { "stay", "activities", "tolls" })
        {
            Assert.Equal("notPriced", costs[name].GetProperty("status").GetString());
            Assert.Equal(JsonValueKind.Null, costs[name].GetProperty("low").ValueKind);
            Assert.Equal(JsonValueKind.Null, costs[name].GetProperty("high").ValueKind);
        }

        Assert.Contains("3 nights at Hotel 1", costs["stay"].GetProperty("basis").GetString());
        Assert.DoesNotContain(trip.GetProperty("costs").EnumerateArray(), c => c.GetProperty("low").ValueKind == JsonValueKind.Number && c.GetProperty("low").GetDecimal() == 0);

        // Meals with a published range are added up per person × 2 people; the known total is only the priced lines.
        var meals = Items(trip).Where(i => i.GetProperty("kind").GetString() == "meal").ToList();
        var ranged = meals.Where(m => m.GetProperty("place").GetProperty("priceRange").ValueKind != JsonValueKind.Null).ToList();
        Assert.Equal(ranged.Sum(m => m.GetProperty("place").GetProperty("priceRange").GetProperty("min").GetDecimal()) * 2, costs["food"].GetProperty("low").GetDecimal());
        Assert.Contains($"{ranged.Count} of {meals.Count} planned meals", costs["food"].GetProperty("basis").GetString());
        Assert.Equal(costs["fuel"].GetProperty("low").GetDecimal() + costs["food"].GetProperty("low").GetDecimal(), trip.GetProperty("knownLow").GetDecimal());
        Assert.Equal("Fake Maps", trip.GetProperty("placesSource").GetString());
        Assert.Contains(trip.GetProperty("assumptions").EnumerateArray(), a => a.GetString()!.Contains("not a booking"));
    }

    [Fact]
    public async Task Places_are_only_planned_when_their_published_hours_cover_the_slot()
    {
        var trip = await PlanAsync(Client(new AustinPlaces()), new { trip = Trip() });
        var placed = Items(trip).Where(i => PlaceId(i) is not null && i.GetProperty("kind").GetString() is "meal" or "activity").ToList();

        // The evening-only sight is the best rated, yet never gets a daytime slot; the dinner-only restaurant only gets dinner.
        Assert.DoesNotContain(placed, i => PlaceId(i) == "sight-evening");
        Assert.All(placed.Where(i => PlaceId(i) == "food-dinner-only"), i => Assert.EndsWith("dinner", i.GetProperty("slot").GetString()));
        Assert.DoesNotContain(placed, i => i.GetProperty("hours").GetString() == "closed");
        Assert.DoesNotContain(Items(trip).SelectMany(i => i.GetProperty("alternatives").EnumerateArray()), a => a.GetProperty("placeId").GetString() == "sight-evening");

        // A place without published hours may be used, but is marked and called out.
        var unverified = placed.Count(i => i.GetProperty("hours").GetString() == "unverified");
        if (unverified > 0)
        {
            Assert.Contains(trip.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("opening hours"));
        }

        // Without a routing provider the drive stays a labelled estimate.
        Assert.True(trip.GetProperty("travel").GetProperty("isEstimate").GetBoolean());
        Assert.Contains("estimate from distance", Item(trip, "d1-out").GetProperty("note").GetString());
    }

    [Fact]
    public async Task The_travellers_picks_and_stay_are_kept_and_replaced_places_stay_away()
    {
        var client = Client(new AustinPlaces());
        var first = await PlanAsync(client, new { trip = Trip() });
        var lunch = PlaceId(Item(first, "d2-lunch"))!;
        var swap = Item(first, "d2-lunch").GetProperty("alternatives")[0].GetProperty("placeId").GetString()!;
        var dinner = PlaceId(Item(first, "d3-dinner"))!;

        var second = await PlanAsync(client, new
        {
            trip = Trip(),
            choices = new Dictionary<string, string> { ["d2-lunch"] = swap, ["d3-dinner"] = dinner, ["stay"] = "hotel-3" },
            avoid = new[] { lunch },
        });

        Assert.Equal(swap, PlaceId(Item(second, "d2-lunch")));
        Assert.True(Item(second, "d2-lunch").GetProperty("chosen").GetBoolean());
        Assert.Equal(dinner, PlaceId(Item(second, "d3-dinner")));
        Assert.Equal("hotel-3", second.GetProperty("stay").GetProperty("placeId").GetString());
        Assert.Equal("hotel-3", PlaceId(Item(second, "d1-checkin")));
        Assert.DoesNotContain(Items(second), i => PlaceId(i) == lunch);
        Assert.DoesNotContain(Items(second).SelectMany(i => i.GetProperty("alternatives").EnumerateArray()), a => a.GetProperty("placeId").GetString() == lunch);
        Assert.Equal(1, Items(second).Count(i => PlaceId(i) == swap));

        // A pick that isn't open then is kept, never moved, and the clash is said.
        var clash = await PlanAsync(client, new { trip = Trip(), choices = new Dictionary<string, string> { ["d2-morning"] = "sight-evening" } });
        Assert.Equal("sight-evening", PlaceId(Item(clash, "d2-morning")));
        Assert.Equal("closed", Item(clash, "d2-morning").GetProperty("hours").GetString());
        Assert.Contains(clash.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("Evening Sight isn't open"));

        // A pick that can't be loaded is planned again, and said.
        var gone = await PlanAsync(client, new { trip = Trip(), choices = new Dictionary<string, string> { ["d2-lunch"] = "no-such-place" } });
        Assert.NotNull(PlaceId(Item(gone, "d2-lunch")));
        Assert.False(Item(gone, "d2-lunch").GetProperty("chosen").GetBoolean());
        Assert.Contains(gone.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("couldn't be loaded"));
    }

    [Fact]
    public async Task Without_a_places_provider_the_days_keep_their_shape_and_say_so()
    {
        var trip = await PlanAsync(Client(null), new { trip = Trip(days: 3) });

        Assert.Equal(3, trip.GetProperty("days").GetArrayLength());
        Assert.All(Items(trip), i => Assert.Null(PlaceId(i)));
        Assert.Equal(JsonValueKind.Null, trip.GetProperty("stay").ValueKind);
        Assert.Equal(JsonValueKind.Null, trip.GetProperty("placesSource").ValueKind);
        Assert.Contains(trip.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("without venues"));
        var costs = trip.GetProperty("costs").EnumerateArray().ToDictionary(c => c.GetProperty("component").GetString()!);
        Assert.Equal("notPriced", costs["food"].GetProperty("status").GetString());
        Assert.Equal("estimate", costs["fuel"].GetProperty("status").GetString());
    }

    // Acceptance G: a provider that fails is said plainly, and nothing is invented in its place.

    [Fact]
    public async Task When_the_places_provider_is_down_the_trip_keeps_its_shape_and_says_so()
    {
        var trip = await PlanAsync(Client(new BrokenPlaces(everything: true), new RoutingWeatherTests.FakeRouting(Road)), new { trip = Trip(days: 3) });

        Assert.Equal(3, trip.GetProperty("days").GetArrayLength());
        Assert.All(Items(trip), i => Assert.Null(PlaceId(i)));
        Assert.Equal(JsonValueKind.Null, trip.GetProperty("stay").ValueKind);
        Assert.Contains(trip.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("Places aren't available right now"));
        // The drive doesn't depend on places: still routed, and fuel still an estimate. Meals have no venue, so no price.
        Assert.Equal("Fake Roads", trip.GetProperty("travel").GetProperty("routeProvider").GetString());
        var costs = trip.GetProperty("costs").EnumerateArray().ToDictionary(c => c.GetProperty("component").GetString()!);
        Assert.Equal("estimate", costs["fuel"].GetProperty("status").GetString());
        Assert.Equal("notPriced", costs["food"].GetProperty("status").GetString());
    }

    [Fact]
    public async Task When_place_searches_fail_the_answer_says_places_could_not_be_loaded()
    {
        var trip = await PlanAsync(Client(new BrokenPlaces(everything: false)), new { trip = Trip(days: 2) });

        Assert.Equal(2, trip.GetProperty("days").GetArrayLength());
        Assert.All(Items(trip), i => Assert.Null(PlaceId(i)));
        Assert.Contains(trip.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("couldn't be loaded"));
    }

    [Fact]
    public async Task When_routing_is_down_the_drive_is_a_labelled_estimate()
    {
        var client = Client(new AustinPlaces(), new RoutingWeatherTests.FakeRouting(null, fail: true));

        var trip = await PlanAsync(client, new { trip = Trip() });
        Assert.True(trip.GetProperty("travel").GetProperty("isEstimate").GetBoolean());
        Assert.Equal(JsonValueKind.Null, trip.GetProperty("travel").GetProperty("routeProvider").ValueKind);
        Assert.Contains("estimate from distance", Item(trip, "d1-out").GetProperty("note").GetString());
        // Places still answer: the days are planned with venues.
        Assert.Contains(Items(trip), i => PlaceId(i) is not null);

        var response = await client.PostAsJsonAsync("/api/trips/discover",
            new { country = "US", origin = new { city = "Dallas" }, days = 4, people = 2, mode = "drive", startDate = Saturday.ToString("yyyy-MM-dd") });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var found = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(0, found.GetProperty("candidates").GetArrayLength());
        Assert.All(found.GetProperty("candidates").EnumerateArray(), c => Assert.True(c.GetProperty("travel").GetProperty("isEstimate").GetBoolean()));
    }

    [Fact]
    public async Task By_air_the_journeys_have_no_times_and_the_fare_is_not_priced()
    {
        var trip = await PlanAsync(Client(new AustinPlaces()), new { trip = Trip("nashville", 3, "fly", budget: 2000) });

        var wayOut = Item(trip, "d1-out");
        Assert.Equal("Fly to Nashville", wayOut.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, wayOut.GetProperty("start").ValueKind);
        Assert.Equal(JsonValueKind.Null, Item(trip, "d3-home").GetProperty("start").ValueKind);
        Assert.Contains(Items(trip, 1), i => i.GetProperty("slot").GetString() == "d1-dinner");
        Assert.Equal(["breakfast", "morning", "lunch", "afternoon", "free", "dinner"], Items(trip, 2).Select(i => i.GetProperty("slot").GetString()![3..]));

        var costs = trip.GetProperty("costs").EnumerateArray().ToDictionary(c => c.GetProperty("component").GetString()!);
        Assert.Equal("notPriced", costs["airfare"].GetProperty("status").GetString());
        Assert.False(costs.ContainsKey("fuel"));
        Assert.Equal(2000m, trip.GetProperty("budget").GetProperty("groupTotal").GetDecimal());
    }

    [Fact]
    public async Task A_drive_follows_the_leaving_time_and_gets_home_by_the_time_asked_for()
    {
        var client = Client(new AustinPlaces(), new RoutingWeatherTests.FakeRouting(Road));

        // Leaving at 6:30 am: the drive (3 h 25 with its break) starts then, and the plan says so without "about".
        var early = await PlanAsync(client, new { trip = Trip(), leaveAt = "06:30", homeBy = "14:00" });
        var start = Saturday.ToDateTime(new TimeOnly(6, 30));
        Assert.Equal((start, start.AddMinutes(205)), (Time(Item(early, "d1-out"), "start"), Time(Item(early, "d1-out"), "end")));
        Assert.Contains(early.GetProperty("assumptions").EnumerateArray(), a => a.GetString()!.StartsWith("You leave at 6:30 am,", StringComparison.Ordinal));

        // Home by 2 pm on the last day: back in time, so the morning sight and lunch that wouldn't fit are left out.
        var lastDay = Saturday.AddDays(3);
        var home = Item(early, "d4-home");
        Assert.True(Time(home, "end") <= lastDay.ToDateTime(new TimeOnly(14, 0)), home.ToString());
        var slots = Items(early, 4).Select(i => i.GetProperty("slot").GetString()).ToList();
        Assert.Contains("d4-checkout", slots);
        Assert.DoesNotContain("d4-lunch", slots);
        Assert.DoesNotContain(early.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("after the", StringComparison.Ordinal));
        Assert.Contains(early.GetProperty("assumptions").EnumerateArray(), a => a.GetString() == "The last day is planned to have you home by 2:00 pm.");

        // Without the times nothing changes: 8 am out, and the last day keeps its sight and lunch.
        var usual = await PlanAsync(client, new { trip = Trip() });
        Assert.Contains("d4-lunch", Items(usual, 4).Select(i => i.GetProperty("slot").GetString()));
        Assert.True(Time(Item(usual, "d4-home"), "end") > lastDay.ToDateTime(new TimeOnly(14, 0)));

        // A time that can't be met is never met silently: check-out moves as early as it can, and the plan says how late it is.
        var tooEarly = await PlanAsync(client, new { trip = Trip(), homeBy = "07:00" });
        var warning = Assert.Single(tooEarly.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.StartsWith("This gets you home about", StringComparison.Ordinal));
        Assert.Contains("after the 7:00 am you asked for", warning.GetString());
        Assert.Contains("you'd need to set off by 3:35 am", warning.GetString());
        Assert.Equal(lastDay.ToDateTime(new TimeOnly(5, 0)), Time(Item(tooEarly, "d4-checkout"), "start"));

        // By air there are no times to shape, and the plan says the two times weren't used.
        var flight = await PlanAsync(client, new { trip = Trip("new-york-city", 3, "fly"), leaveAt = "06:30", homeBy = "20:00" });
        Assert.Equal(JsonValueKind.Null, Item(flight, "d1-out").GetProperty("start").ValueKind);
        Assert.Contains(flight.GetProperty("assumptions").EnumerateArray(), a => a.GetString()!.StartsWith("Your leaving and home-by times aren't used", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_day_trip_goes_out_and_back_with_no_stay()
    {
        var trip = await PlanAsync(Client(new AustinPlaces()), new { trip = new { country = "US", origin = new { city = "Dallas" }, destination = "austin", days = 1, people = 4, mode = "drive" } });

        Assert.True(trip.GetProperty("startDateAssumed").GetBoolean());
        Assert.Equal("Saturday", DateOnly.Parse(trip.GetProperty("startDate").GetString()!, System.Globalization.CultureInfo.InvariantCulture).DayOfWeek.ToString());
        Assert.Contains(trip.GetProperty("assumptions").EnumerateArray(), a => a.GetString()!.Contains("next Saturday"));
        var slots = Items(trip).Select(i => i.GetProperty("slot").GetString()).ToList();
        Assert.Equal("d1-out", slots[0]);
        Assert.Equal("d1-home", slots[^1]);
        Assert.Contains("d1-lunch", slots);
        Assert.DoesNotContain(slots, s => s!.Contains("check"));
        Assert.Equal(JsonValueKind.Null, trip.GetProperty("stay").ValueKind);
        Assert.DoesNotContain(trip.GetProperty("costs").EnumerateArray(), c => c.GetProperty("component").GetString() == "stay");
    }

    [Theory]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"days":3}}""", "destination")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"destination":"austin","startDate":"2020-01-01"}}""", "startDate")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"destination":"austin"},"choices":{"d2-brunch":"abc"}}""", "choices")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"destination":"austin"},"choices":{"d2-lunch":"not a place id!"}}""", "choices")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"destination":"austin"},"avoid":["bad id"]}""", "avoid")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Nowhere at all"},"destination":"austin"}}""", "origin.city")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"destination":"austin"},"leaveAt":"23:30"}""", "leaveAt")]
    [InlineData("""{"trip":{"country":"US","origin":{"city":"Dallas"},"destination":"austin"},"homeBy":"02:00"}""", "homeBy")]
    public async Task Bad_requests_are_rejected(string json, string field)
    {
        var response = await Client(null).PostAsync("/api/trips/itinerary", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
    }

    /// <summary>Places around a point, by what was searched for: hotels, sights (one evening-only, one without hours), restaurants and breakfast spots.</summary>
    [Fact]
    public async Task Sights_lean_towards_the_trip_styles_and_never_include_tour_sellers()
    {
        // Galveston is known for beach and heritage: with no styles picked, mornings go to those; afternoons to general sights.
        var places = new AustinPlaces();
        var galveston = await PlanAsync(Client(places), new
        {
            trip = new { country = "US", origin = new { city = "Houston" }, destination = "galveston", days = 2, people = 2, mode = "drive", startDate = Saturday.ToString("yyyy-MM-dd") },
        });

        Assert.Equal(["beach", "breakfast", "historical landmark", "hotels", "restaurants", "tourist attractions"], places.Searches.Order(StringComparer.Ordinal));
        var mornings = Items(galveston).Where(i => i.GetProperty("slot").GetString()!.EndsWith("-morning", StringComparison.Ordinal)).Select(PlaceId).ToList();
        Assert.Equal(2, mornings.Count);
        Assert.All(mornings, id => Assert.Matches("^(beach|landmark)-", id));
        Assert.StartsWith("sight-", PlaceId(Item(galveston, "d1-afternoon")));
        Assert.Contains("Mornings lean towards what Galveston is known for: beach and heritage.", galveston.GetProperty("assumptions").EnumerateArray().Select(a => a.GetString()));

        // Tour sellers and visitor centres answer a sights search but are never planned or offered, however well rated.
        var offered = Items(galveston).SelectMany(i => i.GetProperty("alternatives").EnumerateArray().Select(a => a.GetProperty("placeId").GetString()).Append(PlaceId(i)));
        Assert.DoesNotContain("sight-tours", offered);
        Assert.DoesNotContain("sight-visitors", offered);

        // A picked style the place suits narrows it to that one (one search fewer).
        var heritage = await PlanAsync(Client(new AustinPlaces()), new
        {
            trip = new
            {
                country = "US", origin = new { city = "Houston" }, destination = "galveston", days = 2, people = 2, mode = "drive", startDate = Saturday.ToString("yyyy-MM-dd"),
                styles = new[] { "heritage" },
            },
        });
        // (The first morning starts before the landmarks open, so it isn't one of them: hours come first.)
        Assert.StartsWith("landmark-", PlaceId(Item(heritage, "d2-morning")));
        Assert.DoesNotContain(Items(heritage), i => PlaceId(i)?.StartsWith("beach-", StringComparison.Ordinal) == true);
        Assert.Contains("Mornings lean towards what you picked: heritage.", heritage.GetProperty("assumptions").EnumerateArray().Select(a => a.GetString()));
    }

    /// <summary>A places provider that is configured but failing: every call, or every call after the status check.</summary>
    private sealed class BrokenPlaces(bool everything) : IPlacesProvider
    {
        private static Exception Down() => new HttpRequestException("down");

        public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            everything ? throw Down() : Task.FromResult(new PlacesProviderStatus(true, "Fake Places"));

        public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken) => throw Down();

        public Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) => throw Down();

        public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) => throw Down();

        public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) => throw Down();

        public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) => throw Down();

        public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) => throw Down();
    }

    private sealed class AustinPlaces : IPlacesProvider
    {
        private static readonly IReadOnlyList<OpeningPeriod> Daytime = Daily("09:00", "18:00");
        private static readonly IReadOnlyList<OpeningPeriod> Evening = Daily("18:00", "23:00");
        private static readonly IReadOnlyList<OpeningPeriod> Kitchen = Daily("11:00", "22:30");
        private static readonly IReadOnlyList<OpeningPeriod> Mornings = Daily("07:00", "14:00");

        private static readonly IReadOnlyList<OpeningPeriod> AlwaysOpen = [new OpeningPeriod(0, "00:00", null, null)];

        private static IReadOnlyList<OpeningPeriod> Daily(string open, string close) =>
            [.. Enumerable.Range(0, 7).Select(day => new OpeningPeriod(day, open, day, close))];

        private static PlaceCandidate Place(string id, string name, string category, double lat, double lng, double rating, int count,
            IReadOnlyList<OpeningPeriod>? periods, PlacePriceRange? range = null) =>
            new("fake", id, name, category, "Austin, TX", lat, lng, rating, count, null, AvailabilityStatus.Unknown, [], null, [], [],
                $"https://maps.example/{id}", null, DateTimeOffset.UtcNow, null, periods, PlaceBusinessStatus.Operational, range);

        public List<string> Searches { get; } = [];

        public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken) => Task.FromResult(new PlacesProviderStatus(true, "Fake Maps"));

        public async Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) =>
            new(await SearchAsync(query, cancellationToken), null);

        public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken)
        {
            var (lat, lng) = (query.Latitude!.Value, query.Longitude!.Value);
            IReadOnlyList<PlaceCandidate> result = query.TextQuery switch
            {
                "hotels" => [.. Enumerable.Range(1, 3).Select(i => Place($"hotel-{i}", $"Hotel {i}", "Hotel", lat + i * 0.004, lng, 4.8 - i * 0.2, 900, null))],
                "tourist attractions" =>
                [
                    Place("sight-evening", "Evening Sight", "Tourist attraction", lat, lng, 5.0, 50_000, Evening),
                    Place("sight-tours", "City Tours", "Tour operator", lat, lng, 5.0, 90_000, Daytime),
                    Place("sight-visitors", "Welcome Desk", "Visitor center", lat, lng, 5.0, 80_000, Daytime),
                    Place("sight-no-hours", "Open Trail", "Park", lat + 0.02, lng + 0.02, 4.6, 3_000, null),
                    .. Enumerable.Range(1, 10).Select(i => Place($"sight-{i}", $"Sight {i}", "Museum", lat + i * 0.006, lng - i * 0.005, 4.7 - i * 0.03, 2_000 + i * 100, Daytime)),
                    new("fake", "sight-shut", "Shut Museum", "Museum", "Austin, TX", lat, lng, 4.9, 9_000, null, AvailabilityStatus.Unknown, [], null, [], [],
                        "https://maps.example/sight-shut", null, DateTimeOffset.UtcNow, null, Daytime, PlaceBusinessStatus.ClosedPermanently),
                ],
                "restaurants" =>
                [
                    Place("food-dinner-only", "Supper Club", "Restaurant", lat + 0.003, lng + 0.001, 4.9, 4_000, Evening, new PlacePriceRange(40, 60, "USD")),
                    Place("food-no-range", "Corner Diner", "Diner", lat + 0.002, lng - 0.002, 4.5, 1_500, Kitchen),
                    .. Enumerable.Range(1, 12).Select(i => Place($"food-{i}", $"Restaurant {i}", "Restaurant", lat + i * 0.005, lng - i * 0.004, 4.6 - i * 0.02, 1_000 + i * 50, Kitchen,
                        new PlacePriceRange(10 + i, 20 + i, "USD"))),
                ],
                "breakfast" => [.. Enumerable.Range(1, 4).Select(i => Place($"cafe-{i}", $"Cafe {i}", "Cafe", lat + i * 0.003, lng + i * 0.002, 4.5, 800, Mornings, new PlacePriceRange(8, 15, "USD")))],
                "beach" => [.. Enumerable.Range(1, 3).Select(i => Place($"beach-{i}", $"Beach {i}", "Beach", lat - i * 0.004, lng + i * 0.004, 4.5, 700, AlwaysOpen))],
                "historical landmark" => [.. Enumerable.Range(1, 3).Select(i => Place($"landmark-{i}", $"Landmark {i}", "Historical landmark", lat + i * 0.003, lng + i * 0.003, 4.4, 600, Daytime))],
                _ => [],
            };
            Searches.Add(query.TextQuery);
            return Task.FromResult(result);
        }

        public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) => Task.FromResult<PlaceExtras?>(null);

        public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) => Task.FromResult<PlaceCandidate?>(null);

        public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) => Task.FromResult<PlaceCity?>(null);

        public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }
}
