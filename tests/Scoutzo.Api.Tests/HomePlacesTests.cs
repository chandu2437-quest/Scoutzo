using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests;

public class HomePlacesTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    private static readonly CuisineItem SouthIndian = new("south-indian", "South Indian", "South Indian");

    [Theory]
    [InlineData(7, "breakfast", "breakfast")]
    [InlineData(12, "lunch", "lunch restaurant")]
    [InlineData(16, "coffee and snacks", "cafe")]
    [InlineData(20, "dinner", "dinner restaurant")]
    [InlineData(1, "late-night food", "late night food")]
    public void Food_follows_the_time_of_day(int hour, string noun, string phrase)
    {
        var search = HomePlacesManager.FoodFor(hour, null);

        Assert.Equal(noun, search.Noun);
        Assert.Equal(phrase, search.Phrase);
    }

    [Fact]
    public void A_cuisine_shapes_restaurant_meals_only()
    {
        var lunch = HomePlacesManager.FoodFor(12, (SouthIndian, "You recently looked for South Indian."));
        Assert.Equal("lunch South Indian restaurant", lunch.Phrase);
        Assert.Equal("South Indian lunch", lunch.Noun);
        Assert.Equal("You recently looked for South Indian.", lunch.Reason);
        Assert.True(lunch.Personal); // headed "For you"

        var breakfast = HomePlacesManager.FoodFor(8, (SouthIndian, "x"));
        Assert.Equal("breakfast", breakfast.Phrase);
        Assert.False(breakfast.Personal); // the cuisine didn't apply: "Top rated"
    }

    [Fact]
    public void Activities_come_from_personal_signals_that_suit_the_hour()
    {
        // Parks close in the evening, so a later interest wins; the reason comes with it.
        var evening = HomePlacesManager.ActivityFor(20, [("outdoors", "From your interests: Outdoors."), ("music", "From your interests: Music.")]);
        Assert.Equal("live music venue", evening.Phrase);
        Assert.Equal("From your interests: Music.", evening.Reason);

        var morning = HomePlacesManager.ActivityFor(8, [("outdoors", "Because you looked at “Sunset picnic”.")]);
        Assert.Equal("park", morning.Phrase);

        // Nothing personal: a sensible default for the hour.
        Assert.Equal("museum", HomePlacesManager.ActivityFor(14, []).Phrase);
        // A signal with no matching kind of place (food) falls through to the default.
        Assert.Equal("A good fit for this time of day.", HomePlacesManager.ActivityFor(14, [("food", "From your interests: Food.")]).Reason);
        Assert.Equal("A good fit for this time of day.", HomePlacesManager.ActivityFor(3, []).Reason);
    }

    [Fact]
    public async Task Home_row_searches_once_near_the_city_or_position()
    {
        var fake = new FakePlaces();
        using var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        var client = Client(app);

        var byCity = await (await client.PostAsJsonAsync("/api/discovery/home-places",
            new { kind = "food", country = "IN", city = "Hyderabad", timeZone = "Asia/Kolkata" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(byCity.GetProperty("available").GetBoolean());
        Assert.Equal("in Hyderabad", byCity.GetProperty("near").GetString());
        Assert.EndsWith("in Hyderabad", byCity.GetProperty("title").GetString());
        Assert.Equal("Hyderabad", fake.Last!.City);
        Assert.Single(fake.Queries);

        var near = await (await client.PostAsJsonAsync("/api/discovery/home-places",
            new { kind = "activity", country = "IN", city = "Hyderabad", latitude = 17.412345, longitude = 78.448765, timeZone = "Asia/Kolkata" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("near you", near.GetProperty("near").GetString());
        Assert.Equal(17.412, fake.Last!.Latitude); // rounded before leaving Scoutzo
        Assert.Null(fake.Last.City);
        Assert.Contains(near.GetProperty("reasons").EnumerateArray(), r => r.GetString()!.Length > 0);
        Assert.Equal(JsonValueKind.Number, near.GetProperty("places")[0].GetProperty("distanceMeters").ValueKind);
        // Signed out, nothing personal: the heading's tag is "Top rated", and the best rated nearby leads.
        Assert.Equal("Top rated", near.GetProperty("tag").GetString());
        var ratings = near.GetProperty("places").EnumerateArray().Select(p => p.GetProperty("place").GetProperty("rating").GetDouble()).ToList();
        Assert.Equal(ratings.OrderByDescending(r => r), ratings);

        // No time zone from the browser: a per-country guess, and the response says so.
        var guessed = await (await client.PostAsJsonAsync("/api/discovery/home-places", new { kind = "food", country = "IN", city = "Hyderabad" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(guessed.GetProperty("reasons").EnumerateArray(), r => r.GetString() == "Assuming Asia/Kolkata time.");

        var nowhere = await (await client.PostAsJsonAsync("/api/discovery/home-places", new { kind = "food", country = "IN" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(nowhere.GetProperty("places").EnumerateArray());
        Assert.Contains("Share your location", nowhere.GetProperty("note").GetString());
    }

    [Fact]
    public async Task Without_a_provider_nothing_is_invented()
    {
        var body = await (await Client(factory).PostAsJsonAsync("/api/discovery/home-places", new { kind = "food", country = "IN", city = "Hyderabad" }))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(body.GetProperty("available").GetBoolean());
        Assert.Empty(body.GetProperty("places").EnumerateArray());
    }

    [Theory]
    [InlineData("""{ "country": "IN" }""")]
    [InlineData("""{ "kind": "food", "country": "GB" }""")]
    [InlineData("""{ "kind": "food", "latitude": 17.4 }""")]
    [InlineData("""{ "kind": "food", "timeZone": "Mars/Olympus" }""")]
    public async Task Invalid_requests_are_400(string json)
    {
        var response = await Client(factory).PostAsync("/api/discovery/home-places", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static HttpClient Client(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    internal sealed class FakePlaces : IPlacesProvider
    {
        public List<PlaceQuery> Queries { get; } = [];

        public PlaceQuery? Last => Queries.LastOrDefault();

        public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new PlacesProviderStatus(true, "Fake Maps"));

        public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken)
        {
            lock (Queries)
            {
                Queries.Add(query);
            }

            IReadOnlyList<PlaceCandidate> result =
            [
                new("fake", "g1", "Fake Place", "Restaurant", "Somewhere", 17.4130, 78.4490, 4.4, 120, null, AvailabilityStatus.Unknown, [], null, [], [], "https://maps.example/g1", null, DateTimeOffset.UtcNow),
            ];
            return Task.FromResult(result);
        }

        /// <summary>Cursors received by paged searches; a first page offers "p.next", the page after it nothing.</summary>
        public List<string?> Cursors { get; } = [];

        public async Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken)
        {
            Cursors.Add(cursor);
            var first = await SearchAsync(query, cancellationToken);
            return cursor is null
                ? new PlacePage(first, "p.next")
                : new PlacePage([first[0] with { ExternalId = "g2", Name = "Second Page Place" }], null);
        }

        public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) => Task.FromResult<PlaceExtras?>(null);

        /// <summary>Known places by id (for plans that keep only the id).</summary>
        public Dictionary<string, PlaceCandidate> Known { get; } = [];

        public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) =>
            Task.FromResult(Known.GetValueOrDefault(externalId));

        public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) =>
            Task.FromResult<PlaceCity?>(city.Equals("Nowhere", StringComparison.OrdinalIgnoreCase) ? null : new PlaceCity("city-" + city.ToLowerInvariant(), city, 33.0462, -96.9942));

        public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }
}
