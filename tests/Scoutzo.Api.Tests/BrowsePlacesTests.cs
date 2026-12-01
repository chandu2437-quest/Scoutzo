using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests;

public class BrowsePlacesTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public async Task Kinds_list_cuisines_and_activities()
    {
        var body = await Client(factory).GetFromJsonAsync<JsonElement>("/api/discovery/places/kinds");

        Assert.Contains(body.GetProperty("cuisines").EnumerateArray(), c => c.GetProperty("code").GetString() == "south-indian");
        Assert.Contains(body.GetProperty("activities").EnumerateArray(), a => a.GetProperty("name").GetString() == "Museums and galleries");
    }

    [Fact]
    public async Task Restaurants_search_once_optionally_by_cuisine()
    {
        var (fake, client) = WithFakePlaces();

        var all = await Browse(client, new { category = "restaurants", country = "IN", city = "Hyderabad", area = "Gachibowli" });
        Assert.Equal("Restaurants", all.GetProperty("title").GetString());
        Assert.Equal("restaurants", fake.Last!.TextQuery);
        Assert.Equal("Gachibowli, Hyderabad", fake.Last.City);
        Assert.Equal("in Gachibowli, Hyderabad", all.GetProperty("near").GetString());

        var southIndian = await Browse(client, new { category = "restaurants", kind = "south-indian", country = "IN", city = "Hyderabad" });
        Assert.Equal("South Indian restaurants", southIndian.GetProperty("title").GetString());
        Assert.Equal("South Indian restaurants", fake.Last!.TextQuery);
        Assert.Equal("south-indian", southIndian.GetProperty("kind").GetString());
        Assert.Equal(2, fake.Queries.Count);
    }

    [Fact]
    public async Task Activities_search_a_kind_or_one_that_suits_the_hour()
    {
        var (fake, client) = WithFakePlaces();

        var museums = await Browse(client, new { category = "activities", kind = "culture", country = "IN", latitude = 17.412345, longitude = 78.448765 });
        Assert.Equal("Museums and galleries", museums.GetProperty("title").GetString());
        Assert.Equal("museum", fake.Last!.TextQuery);
        Assert.Equal(17.412, fake.Last.Latitude); // rounded before leaving Scoutzo
        Assert.Equal("near you", museums.GetProperty("near").GetString());
        Assert.Equal(JsonValueKind.Number, museums.GetProperty("places")[0].GetProperty("distanceMeters").ValueKind);

        var any = await Browse(client, new { category = "activities", country = "IN", city = "Hyderabad", timeZone = "Asia/Kolkata" });
        Assert.Contains(ActivityKinds.All, k => k.Phrase == fake.Last!.TextQuery && k.Code == any.GetProperty("kind").GetString());
    }

    [Fact]
    public async Task Typed_searches_use_the_viewers_words()
    {
        var (fake, client) = WithFakePlaces();

        var pizza = await Browse(client, new { category = "restaurants", query = "  wood fired   pizza ", kind = "south-indian", country = "IN", city = "Hyderabad" });
        Assert.Equal("wood fired pizza restaurant", fake.Last!.TextQuery);
        Assert.Equal("Restaurants for “wood fired pizza”", pizza.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, pizza.GetProperty("kind").ValueKind);

        await Browse(client, new { category = "restaurants", query = "Irani cafe", country = "IN", city = "Hyderabad" });
        Assert.Equal("Irani cafe", fake.Last!.TextQuery);

        var karting = await Browse(client, new { category = "activities", query = "go karting", country = "IN", city = "Hyderabad" });
        Assert.Equal("go karting", fake.Last!.TextQuery);
        Assert.Equal(JsonValueKind.Null, karting.GetProperty("kind").ValueKind);
    }

    [Fact]
    public async Task More_places_come_a_page_at_a_time_with_the_cursor()
    {
        var (fake, client) = WithFakePlaces();
        var request = new { category = "restaurants", country = "IN", city = "Hyderabad", area = "Gachibowli" };

        var first = await Browse(client, request);
        Assert.Equal("p.next", first.GetProperty("nextCursor").GetString());
        Assert.Equal("g1", first.GetProperty("places")[0].GetProperty("place").GetProperty("externalId").GetString());

        var second = await Browse(client, new { request.category, request.country, request.city, request.area, cursor = "p.next" });
        Assert.Equal("g2", second.GetProperty("places")[0].GetProperty("place").GetProperty("externalId").GetString());
        Assert.Equal(JsonValueKind.Null, second.GetProperty("nextCursor").ValueKind);
        Assert.Equal([null, "p.next"], fake.Cursors);
        Assert.Equal(fake.Queries[0], fake.Queries[1]); // the same search, continued
    }

    [Fact]
    public async Task A_chosen_radius_is_a_limit_around_the_position_or_the_city_centre()
    {
        var (fake, client) = WithFakePlaces();

        var nearMe = await Browse(client, new { category = "restaurants", country = "IN", latitude = 17.4123, longitude = 78.4488, radiusKm = 3.2 });
        Assert.Equal(3.2, nearMe.GetProperty("radiusKm").GetDouble());
        Assert.True(fake.Last!.WithinRadiusOnly);
        Assert.Equal(3200, fake.Last.RadiusMeters);

        // No position: the city's centre (looked up once and kept), and the city no longer goes into the words.
        var inCity = await Browse(client, new { category = "restaurants", country = "US", city = "Lewisville", radiusKm = 5 });
        Assert.Equal(5, inCity.GetProperty("radiusKm").GetDouble());
        Assert.Equal(33.046, fake.Last!.Latitude);
        Assert.Null(fake.Last.City);
        Assert.True(fake.Last.WithinRadiusOnly);

        // A typed area has no centre: the search is by name and the answer says no distance was applied.
        var area = await Browse(client, new { category = "restaurants", country = "US", city = "Lewisville", area = "Old Town", radiusKm = 5 });
        Assert.Equal(JsonValueKind.Null, area.GetProperty("radiusKm").ValueKind);
        Assert.False(fake.Last!.WithinRadiusOnly);
        Assert.Equal("Old Town, Lewisville", fake.Last.City);

        // Without a radius nothing changes: the distance stays a preference.
        await Browse(client, new { category = "restaurants", country = "IN", latitude = 17.4123, longitude = 78.4488 });
        Assert.False(fake.Last!.WithinRadiusOnly);
        Assert.Equal(10_000, fake.Last.RadiusMeters);
    }

    [Fact]
    public async Task Without_a_provider_or_a_place_nothing_is_invented()
    {
        var none = await Browse(Client(factory), new { category = "restaurants", country = "IN", city = "Hyderabad" });
        Assert.False(none.GetProperty("available").GetBoolean());

        var (_, client) = WithFakePlaces();
        var nowhere = await Browse(client, new { category = "restaurants", country = "IN" });
        Assert.Empty(nowhere.GetProperty("places").EnumerateArray());
        Assert.Contains("Share your location", nowhere.GetProperty("note").GetString());
    }

    [Fact]
    public async Task A_provider_failure_says_where_it_searched_so_the_page_can_retry()
    {
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => new FailingPlaces())));
        var failed = await Browse(Client(app), new { category = "restaurants", country = "IN", city = "Hyderabad" });
        Assert.Empty(failed.GetProperty("places").EnumerateArray());
        Assert.Equal("in Hyderabad", failed.GetProperty("near").GetString());
        Assert.Contains("couldn't be loaded", failed.GetProperty("note").GetString());
    }

    private sealed class FailingPlaces : IPlacesProvider
    {
        public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken ct) => Task.FromResult(new PlacesProviderStatus(true, "Fake"));
        public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken ct) => throw new HttpRequestException("provider down");
        public Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken ct) => throw new HttpRequestException("provider down");
        public Task<PlaceExtras?> GetExtrasAsync(string placeId, CancellationToken ct) => Task.FromResult<PlaceExtras?>(null);
        public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken ct) => Task.FromResult<PlaceCandidate?>(null);

        public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) =>
            Task.FromResult<PlaceCity?>(city.Equals("Nowhere", StringComparison.OrdinalIgnoreCase) ? null : new PlaceCity("city-" + city.ToLowerInvariant(), city, 33.0462, -96.9942));

        public Task<string?> GetPhotoUriAsync(string name, int maxWidth, CancellationToken ct) => Task.FromResult<string?>(null);
    }

    [Theory]
    [InlineData("""{ "country": "IN", "city": "Hyderabad" }""")]
    [InlineData("""{ "category": "restaurants", "kind": "martian" }""")]
    [InlineData("""{ "category": "activities", "kind": "skydiving" }""")]
    [InlineData("""{ "category": "activities", "latitude": 17.4 }""")]
    [InlineData("""{ "category": "activities", "query": "   " }""")]
    [InlineData("""{ "category": "activities", "radiusKm": 0.5 }""")]
    [InlineData("""{ "category": "activities", "radiusKm": 80 }""")]
    [InlineData("""{ "category": "activities", "cursor": "p" }""")]
    [InlineData("""{ "category": "activities", "cursor": "p.to ken" }""")]
    [InlineData("""{ "category": "restaurants", "query": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" }""")]
    public async Task Invalid_requests_are_400(string json)
    {
        var response = await Client(factory).PostAsync("/api/discovery/places/browse", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private (HomePlacesTests.FakePlaces Fake, HttpClient Client) WithFakePlaces()
    {
        var fake = new HomePlacesTests.FakePlaces();
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        return (fake, Client(app));
    }

    private static async Task<JsonElement> Browse(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/discovery/places/browse", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static HttpClient Client(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }
}
