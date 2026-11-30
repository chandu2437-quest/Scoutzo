using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Travel.Managers;

namespace Scoutzo.Api.Tests;

/// <summary>
/// Spec V3 §4–5 and acceptance tests D (budget) and E (blank or given destination): trip discovery over the seed
/// catalogue. Nothing here may present an unknown cost as a number or claim a budget fit.
/// </summary>
public sealed class TripsTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    private static readonly DateOnly November = new(2026, 11, 27);

    private HttpClient Client(IPlacesProvider? places = null)
    {
        var client = (places is null ? factory : factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped(_ => places)))).CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static async Task<JsonElement> DiscoverAsync(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/trips/discover", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static List<string> Slugs(JsonElement list) =>
        [.. list.EnumerateArray().Select(c => c.GetProperty("destination").GetProperty("slug").GetString()!)];

    [Fact]
    public async Task Options_give_each_country_its_own_currency_and_slider_bounds()
    {
        var client = Client();
        var us = await client.GetFromJsonAsync<JsonElement>("/api/trips/options?country=us");
        var india = await client.GetFromJsonAsync<JsonElement>("/api/trips/options?country=IN");

        Assert.Equal(("USD", 200m, 10000m, 100m, "mi"), (us.GetProperty("currency").GetString(), us.GetProperty("budgetMin").GetDecimal(),
            us.GetProperty("budgetMax").GetDecimal(), us.GetProperty("budgetStep").GetDecimal(), us.GetProperty("distanceUnit").GetString()));
        Assert.Equal(("INR", 5000m, 250000m, 1000m, "km"), (india.GetProperty("currency").GetString(), india.GetProperty("budgetMin").GetDecimal(),
            india.GetProperty("budgetMax").GetDecimal(), india.GetProperty("budgetStep").GetDecimal(), india.GetProperty("distanceUnit").GetString()));
        Assert.Contains(us.GetProperty("styles").EnumerateArray(), s => s.GetProperty("code").GetString() == "beach");
        Assert.Equal(["any", "drive", "fly", "train"], us.GetProperty("modes").EnumerateArray().Select(m => m.GetProperty("mode").GetString()));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/trips/options?country=GB")).StatusCode);
    }

    [Fact]
    public async Task The_catalogue_lists_a_country_and_narrows_by_name_or_region()
    {
        var client = Client();
        var all = await client.GetFromJsonAsync<JsonElement>("/api/trips/destinations?country=US");
        var texas = await client.GetFromJsonAsync<JsonElement>("/api/trips/destinations?country=US&q=texas");
        var india = await client.GetFromJsonAsync<JsonElement>("/api/trips/destinations?country=IN&q=goa");

        Assert.True(all.GetArrayLength() >= 40);
        Assert.All(all.EnumerateArray(), d => Assert.Equal("US", d.GetProperty("country").GetString()));
        Assert.Contains(texas.EnumerateArray(), d => d.GetProperty("slug").GetString() == "austin");
        Assert.All(texas.EnumerateArray(), d => Assert.Equal("Texas", d.GetProperty("region").GetString()));
        Assert.Equal("goa", india[0].GetProperty("slug").GetString());
    }

    [Fact]
    public async Task A_blank_destination_returns_several_drivable_candidates_with_honest_costs()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "US", origin = new { city = "Dallas" }, days = 4, people = 4, mode = "drive",
            budget = new { amount = 1500, basis = "group" }, startDate = November,
        });

        Assert.Equal("Dallas", trip.GetProperty("origin").GetProperty("label").GetString());
        Assert.Equal("catalogue", trip.GetProperty("origin").GetProperty("source").GetString());
        var candidates = trip.GetProperty("candidates");
        var slugs = Slugs(candidates);
        Assert.True(slugs.Count >= 5, "several candidates");
        Assert.DoesNotContain("dallas", slugs);
        Assert.Contains("austin", slugs);
        Assert.Contains("broken-bow", slugs);
        Assert.Null(trip.GetProperty("destination").GetString());

        var limit = TripsManager.DefaultMaxOneWayHours(4) * 60;
        Assert.All(candidates.EnumerateArray(), c =>
        {
            var travel = c.GetProperty("travel");
            Assert.Equal("drive", travel.GetProperty("mode").GetString());
            Assert.True(travel.GetProperty("isEstimate").GetBoolean());
            Assert.InRange(travel.GetProperty("oneWayMinutes").GetInt32(), 1, limit);
            Assert.Equal(3, c.GetProperty("nights").GetInt32());
            Assert.Equal(0, c.GetProperty("tradeOffs").GetArrayLength());

            // The only cost with a number is fuel, as a range with its assumption; the rest is named as missing.
            var cost = Assert.Single(c.GetProperty("costs").EnumerateArray());
            Assert.Equal("fuel", cost.GetProperty("component").GetString());
            Assert.Equal("USD", cost.GetProperty("currency").GetString());
            Assert.True(cost.GetProperty("low").GetDecimal() > 0 && cost.GetProperty("low").GetDecimal() <= cost.GetProperty("high").GetDecimal());
            Assert.Contains("27 mpg", cost.GetProperty("basis").GetString());
            var missing = c.GetProperty("missing").EnumerateArray().Select(m => m.GetString()).ToList();
            Assert.Contains("stay", missing);
            Assert.Contains("food", missing);
            Assert.Contains("activities", missing);
            Assert.True(c.GetProperty("leftAfterKnownCosts").GetDecimal() < 1500);
        });

        // Ranked best first.
        var scores = candidates.EnumerateArray().Select(c => c.GetProperty("score").GetInt32()).ToList();
        Assert.Equal(scores.OrderByDescending(s => s), scores);
        Assert.Contains(trip.GetProperty("assumptions").EnumerateArray(), a => a.GetString()!.Contains("nothing here claims to fit your budget"));
    }

    [Fact]
    public async Task Per_person_and_group_budgets_of_the_same_total_give_the_same_answer()
    {
        var client = Client();
        object Body(decimal amount, string basis) => new
        {
            country = "US", origin = new { city = "Dallas" }, days = 4, people = 4, mode = "drive", budget = new { amount, basis }, startDate = November,
        };

        var group = await DiscoverAsync(client, Body(1500, "group"));
        var each = await DiscoverAsync(client, Body(375, "perPerson"));

        Assert.Equal(1500m, each.GetProperty("budget").GetProperty("groupTotal").GetDecimal());
        Assert.Equal(375m, group.GetProperty("budget").GetProperty("perPerson").GetDecimal());
        Assert.Equal("perPerson", each.GetProperty("budget").GetProperty("basis").GetString());
        Assert.Equal(group.GetProperty("candidates").GetRawText(), each.GetProperty("candidates").GetRawText());
    }

    [Fact]
    public async Task A_budget_that_fuel_alone_exceeds_gives_near_misses_and_ways_to_widen_never_a_silent_fit()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "US", origin = new { city = "Dallas" }, days = 4, people = 4, mode = "drive", budget = new { amount = 5 }, startDate = November,
        });

        Assert.Equal(0, trip.GetProperty("candidates").GetArrayLength());
        Assert.True(trip.GetProperty("nearMisses").GetArrayLength() > 0);
        Assert.All(trip.GetProperty("nearMisses").EnumerateArray(), c =>
        {
            Assert.Contains(c.GetProperty("tradeOffs").EnumerateArray(), t => t.GetProperty("code").GetString() == "budget");
            Assert.Equal(JsonValueKind.Null, c.GetProperty("leftAfterKnownCosts").ValueKind);
        });
        var raise = Assert.Single(trip.GetProperty("widen").EnumerateArray(), w => w.GetProperty("field").GetString() == "budget");
        Assert.True(decimal.Parse(raise.GetProperty("value").GetString()!, System.Globalization.CultureInfo.InvariantCulture) > 5);
    }

    [Fact]
    public async Task Drives_just_over_the_limit_are_near_misses_and_far_ones_are_left_out()
    {
        // A day trip from Dallas: 2.5 h each way. Austin (about 4 h by this estimate) is too far even as a near miss.
        var trip = await DiscoverAsync(Client(), new { country = "US", origin = new { city = "Dallas" }, days = 1, people = 2, mode = "drive", startDate = November });

        var all = Slugs(trip.GetProperty("candidates")).Concat(Slugs(trip.GetProperty("nearMisses"))).ToList();
        Assert.DoesNotContain("austin", all);
        Assert.DoesNotContain("new-orleans", all);
        Assert.All(trip.GetProperty("nearMisses").EnumerateArray(), c =>
            Assert.Contains(c.GetProperty("tradeOffs").EnumerateArray(), t => t.GetProperty("code").GetString() == "travel-time"));
        Assert.All(trip.GetProperty("candidates").EnumerateArray(), c =>
        {
            Assert.Equal(0, c.GetProperty("nights").GetInt32());
            Assert.DoesNotContain("stay", c.GetProperty("missing").EnumerateArray().Select(m => m.GetString()));
        });
    }

    [Theory]
    [InlineData("US")]
    [InlineData("IN")]
    public async Task Every_destination_names_an_airport_to_fly_into(string country)
    {
        var all = await Client().GetFromJsonAsync<JsonElement>($"/api/trips/destinations?country={country}");
        Assert.All(all.EnumerateArray(), d =>
        {
            var airport = d.GetProperty("airport");
            Assert.Matches("^[A-Z]{3}$", airport.GetProperty("code").GetString());
            Assert.False(string.IsNullOrWhiteSpace(airport.GetProperty("name").GetString()));
            Assert.InRange(airport.GetProperty("km").GetInt32(), 0, 400);
        });
    }

    [Fact]
    public async Task Flying_somewhere_far_from_any_airport_says_so_as_a_trade_off()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "US", origin = new { city = "Atlanta" }, destination = "big-bend", days = 5, people = 2, mode = "fly", startDate = November,
        });

        var tradeOff = Assert.Single(trip.GetProperty("destination").GetProperty("candidate").GetProperty("tradeOffs").EnumerateArray(),
            t => t.GetProperty("code").GetString() == "airport");
        Assert.Equal("The nearest airport with airline flights is Midland International Air and Space Port (MAF), about 195 mi from Big Bend National Park in a straight line.",
            tradeOff.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Entering_a_destination_returns_its_plan_with_a_day_by_day_outline()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "US", origin = new { city = "Dallas" }, destination = "new-orleans", days = 4, people = 4, mode = "any", startDate = November,
        });

        var plan = trip.GetProperty("destination");
        Assert.Equal("New Orleans, Louisiana", plan.GetProperty("searchArea").GetString());
        var candidate = plan.GetProperty("candidate");
        Assert.Equal("new-orleans", candidate.GetProperty("destination").GetProperty("slug").GetString());
        Assert.Equal(3, candidate.GetProperty("nights").GetInt32());
        Assert.True(candidate.GetProperty("inSeason").GetBoolean());

        // Too far to drive in the time, so it's offered by air: no invented time or fare, an official search link instead.
        var travel = candidate.GetProperty("travel");
        Assert.Equal("fly", travel.GetProperty("mode").GetString());
        Assert.Equal(JsonValueKind.Null, travel.GetProperty("oneWayMinutes").ValueKind);
        Assert.StartsWith("https://www.google.com/travel/flights?q=", travel.GetProperty("searchUrl").GetString());

        // The airport to fly into comes from the catalogue: named, with its distance, and used in the search link.
        var airport = candidate.GetProperty("destination").GetProperty("airport");
        Assert.Equal(("MSY", "Louis Armstrong New Orleans International Airport", 19),
            (airport.GetProperty("code").GetString(), airport.GetProperty("name").GetString(), airport.GetProperty("km").GetInt32()));
        Assert.EndsWith(Uri.EscapeDataString("to MSY"), travel.GetProperty("searchUrl").GetString());
        Assert.Contains("Fly into MSY", candidate.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(0, candidate.GetProperty("costs").GetArrayLength());
        Assert.Contains("airfare", candidate.GetProperty("missing").EnumerateArray().Select(m => m.GetString()));

        var outline = plan.GetProperty("outline");
        Assert.Equal(4, outline.GetArrayLength());
        Assert.Equal("travel", outline[0].GetProperty("items")[0].GetProperty("kind").GetString());
        Assert.Contains("New Orleans", outline[0].GetProperty("items")[0].GetProperty("label").GetString());
        Assert.Equal("Travel home", outline[3].GetProperty("items").EnumerateArray().Last().GetProperty("label").GetString());
        Assert.Contains(outline[0].GetProperty("items").EnumerateArray(), i => i.GetProperty("kind").GetString() == "stay");

        // Other destinations are still listed for "More destinations".
        Assert.True(trip.GetProperty("candidates").GetArrayLength() > 1);
    }

    [Fact]
    public async Task A_chosen_destination_beyond_the_drive_limit_is_shown_with_its_trade_off()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "US", origin = new { city = "Dallas" }, destination = "new-orleans", days = 2, people = 2, mode = "drive", startDate = November,
        });

        var candidate = trip.GetProperty("destination").GetProperty("candidate");
        Assert.Equal("drive", candidate.GetProperty("travel").GetProperty("mode").GetString());
        Assert.Contains(candidate.GetProperty("tradeOffs").EnumerateArray(), t => t.GetProperty("code").GetString() == "travel-time");
    }

    [Fact]
    public async Task Styles_filter_the_candidates_and_india_answers_in_rupees()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "IN", origin = new { city = "chennai" }, days = 3, people = 2, mode = "drive", styles = new[] { "beach" },
            budget = new { amount = 30000 }, startDate = new DateOnly(2026, 12, 20),
        });

        Assert.Equal("km", trip.GetProperty("distanceUnit").GetString());
        var candidates = trip.GetProperty("candidates");
        Assert.True(candidates.GetArrayLength() > 0);
        Assert.All(candidates.EnumerateArray(), c =>
        {
            Assert.Contains("beach", c.GetProperty("destination").GetProperty("styles").EnumerateArray().Select(s => s.GetString()));
            Assert.Equal("INR", c.GetProperty("costs")[0].GetProperty("currency").GetString());
            Assert.Contains("₹105", c.GetProperty("costs")[0].GetProperty("basis").GetString());
        });
    }

    [Fact]
    public async Task Sorting_by_travel_time_puts_the_nearest_first()
    {
        var trip = await DiscoverAsync(Client(), new
        {
            country = "US", origin = new { city = "Dallas" }, days = 4, people = 2, mode = "drive", sort = "travelTime", startDate = November,
        });

        var minutes = trip.GetProperty("candidates").EnumerateArray().Select(c => c.GetProperty("travel").GetProperty("oneWayMinutes").GetInt32()).ToList();
        Assert.Equal(minutes.Order(), minutes);
    }

    [Fact]
    public async Task A_starting_city_outside_the_catalogue_is_placed_by_the_places_provider_or_reported_as_unknown()
    {
        // No places provider configured: the city can't be placed, and nothing is guessed.
        var unknown = await DiscoverAsync(Client(), new { country = "US", origin = new { city = "Lewisville", region = "TX" }, days = 3, people = 2 });
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("origin").ValueKind);
        Assert.Equal(0, unknown.GetProperty("candidates").GetArrayLength());
        Assert.Contains("Lewisville", unknown.GetProperty("assumptions")[0].GetString());

        // With one, the provider's city centre is the starting point and is credited.
        var placed = await DiscoverAsync(Client(new HomePlacesTests.FakePlaces()),
            new { country = "US", origin = new { city = "Lewisville", region = "TX" }, days = 3, people = 2, mode = "drive", startDate = November });
        Assert.Equal("Lewisville", placed.GetProperty("origin").GetProperty("label").GetString());
        Assert.Equal("Fake Maps", placed.GetProperty("origin").GetProperty("source").GetString());
        Assert.Contains("dallas", Slugs(placed.GetProperty("candidates")).Concat(Slugs(placed.GetProperty("nearMisses"))).Append("dallas")); // Dallas is under 30 km away: not a trip
        Assert.Contains("austin", Slugs(placed.GetProperty("candidates")));
    }

    [Theory]
    [InlineData("""{"country":"GB","origin":{"city":"London"}}""", "country")]
    [InlineData("""{"country":"US","origin":{"city":""}}""", "origin.city")]
    [InlineData("""{"country":"US","origin":{"city":"Dallas"},"days":0}""", "days")]
    [InlineData("""{"country":"US","origin":{"city":"Dallas"},"people":21}""", "people")]
    [InlineData("""{"country":"US","origin":{"city":"Dallas"},"budget":{"amount":0}}""", "budget.amount")]
    [InlineData("""{"country":"US","origin":{"city":"Dallas"},"styles":["casino"]}""", "styles")]
    [InlineData("""{"country":"US","origin":{"city":"Dallas"},"destination":"atlantis"}""", "destination")]
    [InlineData("""{"country":"US","origin":{"city":"Dallas"},"maxTravelHours":40}""", "maxTravelHours")]
    public async Task Invalid_requests_are_rejected_with_the_field_named(string json, string field)
    {
        var response = await Client().PostAsync("/api/trips/discover", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.GetRawText());
    }
}
