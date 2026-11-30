using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Discovery.BusinessObjects;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.GooglePlaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Scoutzo.Api.Tests;

/// <summary>Google Places mapping and requests, and POST /api/discovery/places with and without a provider.</summary>
public class PlacesTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    /// <summary>Shaped like a Places API (New) searchText response for our field mask.</summary>
    private const string GoogleResponse = """
        {
          "places": [
            {
              "id": "ChIJabc",
              "displayName": { "text": "Chai Point", "languageCode": "en" },
              "formattedAddress": "Road No. 1, Banjara Hills, Hyderabad",
              "location": { "latitude": 17.4126, "longitude": 78.4482 },
              "rating": 4.4,
              "userRatingCount": 1287,
              "priceLevel": "PRICE_LEVEL_INEXPENSIVE",
              "primaryTypeDisplayName": { "text": "Tea House", "languageCode": "en" },
              "currentOpeningHours": { "openNow": true },
              "regularOpeningHours": { "weekdayDescriptions": ["Monday: 7:00 AM – 11:00 PM", "Tuesday: 7:00 AM – 11:00 PM"] },
              "editorialSummary": { "text": "Casual spot for masala chai and snacks." },
              "reviews": [
                { "rating": 5, "text": { "text": "Great samosas." }, "relativePublishTimeDescription": "a week ago", "authorAttribution": { "displayName": "A. Reviewer", "uri": "https://maps.google.com/contrib/1" } },
                { "rating": 4, "text": { "text": "Busy in the evening." }, "relativePublishTimeDescription": "a month ago", "authorAttribution": { "displayName": "B. Reviewer" } },
                { "rating": 3, "text": { "text": "" } },
                { "rating": 5, "text": { "text": "Lovely." } },
                { "rating": 5, "text": { "text": "Fourth with text." } }
              ],
              "googleMapsUri": "https://maps.google.com/?cid=1",
              "websiteUri": "https://example.com",
              "outdoorSeating": true,
              "servesVegetarianFood": true,
              "liveMusic": false
            },
            { "id": "ChIJnomaps", "displayName": { "text": "No link" } }
          ]
        }
        """;

    [Fact]
    public void Google_results_map_to_candidates_with_only_reported_facts()
    {
        var response = JsonSerializer.Deserialize<GoogleSearchResponse>(GoogleResponse, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var now = DateTimeOffset.UtcNow;

        var candidates = response.Places!.Select(p => GooglePlacesMapper.ToCandidate(p, now)).OfType<PlaceCandidate>().ToList();

        var place = Assert.Single(candidates); // the result without a Maps link can't be attributed, so it's dropped
        Assert.Equal("Chai Point", place.Name);
        Assert.Equal("Tea House", place.Category);
        Assert.Equal(4.4, place.Rating);
        Assert.Equal(1287, place.RatingCount);
        Assert.Equal(1, place.PriceLevel);
        Assert.Equal(AvailabilityStatus.Open, place.AvailabilityStatus);
        Assert.Equal(2, place.WeekdayHours.Count);
        Assert.Equal(["Outdoor seating", "Vegetarian options"], place.Highlights); // liveMusic: false is not shown
        Assert.Equal(3, place.Reviews.Count); // reviews without text are skipped; at most three
        Assert.Equal("A. Reviewer", place.Reviews[0].AuthorName);
        Assert.Equal("https://maps.google.com/?cid=1", place.SourceUrl);
        Assert.Null(place.Photo); // the sample has no photos
    }

    [Fact]
    public async Task Google_request_sends_the_key_field_mask_and_city_or_location_bias()
    {
        var handler = new RecordingHandler(GoogleResponse);
        var provider = new GooglePlacesClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://places.googleapis.com/v1/") },
            Options.Create(new GooglePlacesOptions { ApiKey = "test-key" }),
            TimeProvider.System);

        var byCity = await provider.SearchAsync(new PlaceQuery("street food", "IN", "Hyderabad", null, null, 10_000, "en", 8), CancellationToken.None);
        Assert.Single(byCity);
        Assert.Equal("https://places.googleapis.com/v1/places:searchText", handler.Last!.RequestUri!.ToString());
        Assert.Equal("test-key", handler.Last!.Headers.GetValues("X-Goog-Api-Key").Single());
        // Searches stay out of the costlier "Atmosphere" tier: no reviews, summaries or amenities.
        var mask = handler.Last.Headers.GetValues("X-Goog-FieldMask").Single();
        Assert.Contains("places.rating", mask);
        Assert.Contains("places.photos", mask);
        Assert.DoesNotContain("reviews", mask);
        Assert.DoesNotContain("editorialSummary", mask);
        Assert.DoesNotContain("outdoorSeating", mask);
        Assert.Equal("street food in Hyderabad", handler.LastBody!.Value.GetProperty("textQuery").GetString());
        Assert.False(handler.LastBody.Value.TryGetProperty("locationBias", out _));

        await provider.SearchAsync(new PlaceQuery("street food", "IN", "Hyderabad", 17.4, 78.45, 10_000, "en", 8), CancellationToken.None);
        Assert.Equal("street food", handler.LastBody!.Value.GetProperty("textQuery").GetString());
        Assert.Equal(17.4, handler.LastBody.Value.GetProperty("locationBias").GetProperty("circle").GetProperty("center").GetProperty("latitude").GetDouble());

        await provider.SearchAsync(new PlaceQuery("cafe", "IN", "Hyderabad", null, null, 10_000, "en", 8, OpenNow: true, MinRating: 4.3, MaxPriceLevel: 2), CancellationToken.None);
        Assert.True(handler.LastBody!.Value.GetProperty("openNow").GetBoolean());
        Assert.Equal(4.0, handler.LastBody.Value.GetProperty("minRating").GetDouble());
        Assert.Equal(["PRICE_LEVEL_INEXPENSIVE", "PRICE_LEVEL_MODERATE"],
            handler.LastBody.Value.GetProperty("priceLevels").EnumerateArray().Select(p => p.GetString()));
        Assert.False(handler.LastBody.Value.TryGetProperty("includedType", out _));

        // A clear kind of place keeps only that type, so "park" never brings an office called "… Park".
        var parks = await provider.SearchAsync(new PlaceQuery("park", "IN", "Hyderabad", 17.4, 78.45, 10_000, "en", 8), CancellationToken.None);
        Assert.Single(parks);
        Assert.Equal("park", handler.LastBody!.Value.GetProperty("includedType").GetString());
        Assert.True(handler.LastBody.Value.GetProperty("strictTypeFiltering").GetBoolean());
    }

    [Fact]
    public async Task Paged_searches_continue_the_same_search_and_a_chosen_radius_is_a_limit()
    {
        var withToken = GoogleResponse.TrimEnd()[..^1] + """, "nextPageToken": "tok-1" }""";
        var handler = new RecordingHandler(withToken);
        var provider = new GooglePlacesClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://places.googleapis.com/v1/") },
            Options.Create(new GooglePlacesOptions { ApiKey = "test-key" }),
            TimeProvider.System);

        // A plain search: the cursor remembers it was the plain one.
        var food = new PlaceQuery("street food", "IN", null, 17.4, 78.45, 10_000, "en", 20);
        var first = await provider.SearchPageAsync(food, null, CancellationToken.None);
        Assert.Equal("p.tok-1", first.NextCursor);
        Assert.EndsWith(",nextPageToken", handler.Last!.Headers.GetValues("X-Goog-FieldMask").Single());
        Assert.False(handler.LastBody!.Value.TryGetProperty("pageToken", out _));

        await provider.SearchPageAsync(food, first.NextCursor, CancellationToken.None);
        Assert.Equal("tok-1", handler.LastBody!.Value.GetProperty("pageToken").GetString());
        Assert.Equal("street food", handler.LastBody.Value.GetProperty("textQuery").GetString());
        Assert.Equal(2, handler.Count); // one request a page

        // A typed search continues typed, in one request (no plain fallback for a later page).
        var parks = new PlaceQuery("park", "IN", null, 17.4, 78.45, 10_000, "en", 20);
        var typed = await provider.SearchPageAsync(parks, null, CancellationToken.None);
        Assert.Equal("t.tok-1", typed.NextCursor);
        await provider.SearchPageAsync(parks, typed.NextCursor, CancellationToken.None);
        Assert.Equal("park", handler.LastBody!.Value.GetProperty("includedType").GetString());
        Assert.Equal("tok-1", handler.LastBody.Value.GetProperty("pageToken").GetString());
        Assert.Equal(4, handler.Count);

        // A cursor that isn't ours costs nothing.
        Assert.Empty((await provider.SearchPageAsync(food, "x.tok", CancellationToken.None)).Places);
        Assert.Empty((await provider.SearchPageAsync(food, "t.tok", CancellationToken.None)).Places); // "street food" has no typed search
        Assert.Equal(4, handler.Count);

        // Searches that can't be continued don't ask for a token.
        await provider.SearchAsync(food, CancellationToken.None);
        Assert.DoesNotContain("nextPageToken", handler.Last!.Headers.GetValues("X-Goog-FieldMask").Single());

        // A chosen radius restricts the search to the box around it and drops what's beyond the radius.
        var within = await provider.SearchPageAsync(food with { RadiusMeters = 2_000, WithinRadiusOnly = true }, null, CancellationToken.None);
        var box = handler.LastBody!.Value.GetProperty("locationRestriction").GetProperty("rectangle");
        Assert.InRange(box.GetProperty("low").GetProperty("latitude").GetDouble(), 17.38, 17.39);
        Assert.InRange(box.GetProperty("high").GetProperty("longitude").GetDouble(), 78.46, 78.47);
        Assert.False(handler.LastBody.Value.TryGetProperty("locationBias", out _));
        Assert.Single(within.Places); // Chai Point is 1.4 km away
        Assert.Empty((await provider.SearchPageAsync(food with { RadiusMeters = 1_000, WithinRadiusOnly = true }, null, CancellationToken.None)).Places);
    }

    [Fact]
    public void Far_away_places_are_dropped_around_a_point()
    {
        var near = new PlaceCandidate("google", "a", "Near", null, null, 17.45, 78.38, null, null, null, AvailabilityStatus.Unknown, [], null, [], [], "u", null, DateTimeOffset.UtcNow);
        var delhi = near with { ExternalId = "b", Latitude = 28.61, Longitude = 77.21 };
        var noCoordinates = near with { ExternalId = "c", Latitude = null, Longitude = null };

        var kept = GooglePlacesClient.WithinReach([near, delhi, noCoordinates], new PlaceQuery("museum", "IN", null, 17.44, 78.37, 10_000, "en", 20));
        Assert.Equal(["a", "c"], kept.Select(p => p.ExternalId));

        // Searching a city by name (no point): nothing to measure from, so nothing is dropped.
        Assert.Equal(3, GooglePlacesClient.WithinReach([near, delhi, noCoordinates], new PlaceQuery("museum", "IN", "Hyderabad", null, null, 10_000, "en", 20)).Count);
    }

    [Fact]
    public async Task Google_typed_search_falls_back_to_plain_text_when_nothing_of_that_type_is_near()
    {
        var handler = new RecordingHandler("""{ "places": [] }""");
        var provider = new GooglePlacesClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://places.googleapis.com/v1/") },
            Options.Create(new GooglePlacesOptions { ApiKey = "test-key" }),
            TimeProvider.System);

        await provider.SearchAsync(new PlaceQuery("observatory", "IN", "Hyderabad", null, null, 10_000, "en", 8), CancellationToken.None);
        Assert.Equal(2, handler.Count);
        Assert.False(handler.LastBody!.Value.TryGetProperty("includedType", out _));

        await provider.SearchAsync(new PlaceQuery("brunch restaurant", "IN", "Hyderabad", null, null, 10_000, "en", 8), CancellationToken.None);
        Assert.Equal(3, handler.Count); // free-text searches are one call, typed or not
    }

    [Fact]
    public async Task Google_extras_bring_what_the_card_doesnt_show()
    {
        var handler = new RecordingHandler("""
            {
              "editorialSummary": { "text": "Cosy rooftop." },
              "generativeSummary": { "overview": { "text": "Rooftop grill known for kebabs." }, "disclosureText": { "text": "Summarized with Gemini" } },
              "reviewSummary": { "text": { "text": "People like the view." }, "disclosureText": { "text": "Summarized with Gemini" } },
              "priceRange": { "startPrice": { "currencyCode": "INR", "units": "400" }, "endPrice": { "currencyCode": "INR", "units": "800" } },
              "nationalPhoneNumber": "040 1234 5678",
              "utcOffsetMinutes": 330,
              "currentOpeningHours": { "openNow": true, "nextCloseTime": "2026-11-20T18:00:00Z" },
              "servesDinner": true, "servesCocktails": true, "servesBreakfast": false,
              "liveMusic": true, "reservable": true,
              "parkingOptions": { "valetParking": true, "freeStreetParking": false },
              "paymentOptions": { "acceptsNfc": true },
              "accessibilityOptions": { "wheelchairAccessibleEntrance": true },
              "reviews": [ { "rating": 5, "text": { "text": "Lovely view." }, "authorAttribution": { "displayName": "C. Reviewer" } } ]
            }
            """);
        var provider = new GooglePlacesClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://places.googleapis.com/v1/") },
            Options.Create(new GooglePlacesOptions { ApiKey = "test-key" }),
            TimeProvider.System);

        var extras = (await provider.GetExtrasAsync("ChIJabc", CancellationToken.None))!;

        Assert.Equal("https://places.googleapis.com/v1/places/ChIJabc?languageCode=en", handler.Last!.RequestUri!.ToString());
        var mask = handler.Last.Headers.GetValues("X-Goog-FieldMask").Single();
        Assert.Contains("parkingOptions", mask);
        Assert.Contains("priceRange", mask);
        Assert.Equal("Cosy rooftop.", extras.Summary);
        Assert.Equal("Rooftop grill known for kebabs.", extras.Overview!.Text);
        Assert.Equal("Summarized with Gemini", extras.ReviewSummary!.Disclosure);
        Assert.Equal(new PlacePriceRange(400, 800, "INR"), extras.PriceRange);
        Assert.Equal("040 1234 5678", extras.Phone);
        Assert.Equal("23:30", extras.NextClosesAt); // 18:00 UTC in the place's +05:30
        Assert.Null(extras.NextOpensAt);
        Assert.Equal(["Serves", "Vibe", "Service", "Parking", "Payments", "Accessibility"], extras.Features.Select(g => g.Name));
        Assert.Equal(["Dinner", "Cocktails"], extras.Features.Single(g => g.Name == "Serves").Items); // false is never shown
        Assert.Equal(["Valet"], extras.Features.Single(g => g.Name == "Parking").Items);
        Assert.Equal("C. Reviewer", Assert.Single(extras.Reviews).AuthorName);

        handler.Reset();
        Assert.Null(await provider.GetExtrasAsync("../evil", CancellationToken.None));
        Assert.Null(handler.Last);
    }

    [Fact]
    public async Task Google_photos_resolve_to_a_short_lived_url_without_exposing_the_key()
    {
        var handler = new RecordingHandler("""{ "name": "places/ChIJabc/photos/AbC_1", "photoUri": "https://lh3.googleusercontent.com/p/xyz" }""");
        var provider = new GooglePlacesClient(
            new HttpClient(handler) { BaseAddress = new Uri("https://places.googleapis.com/v1/") },
            Options.Create(new GooglePlacesOptions { ApiKey = "test-key" }),
            TimeProvider.System);

        Assert.Equal("https://lh3.googleusercontent.com/p/xyz", await provider.GetPhotoUriAsync("places/ChIJabc/photos/AbC_1", 480, CancellationToken.None));
        Assert.Equal("https://places.googleapis.com/v1/places/ChIJabc/photos/AbC_1/media?maxWidthPx=480&skipHttpRedirect=true", handler.Last!.RequestUri!.ToString());

        // Anything that isn't a Google photo name is refused before any request is made.
        handler.Reset();
        Assert.Null(await provider.GetPhotoUriAsync("https://evil.example/x", 480, CancellationToken.None));
        Assert.Null(await provider.GetPhotoUriAsync("places/../../secrets", 480, CancellationToken.None));
        Assert.Null(handler.Last);
    }

    [Fact]
    public void Distance_is_great_circle_metres()
    {
        // Charminar to Hyderabad's Golconda Fort is about 8.6 km.
        Assert.InRange(NearbyPlacesManager.DistanceMeters(17.3616, 78.4747, 17.3833, 78.4011), 8_000, 8_800);
    }

    [Fact]
    public async Task Without_a_provider_nothing_is_invented()
    {
        var body = await Find(Client(factory), await IdeaId(Client(factory), "street food"), lat: 17.41, lng: 78.44);

        Assert.False(body.GetProperty("available").GetBoolean());
        Assert.Empty(body.GetProperty("places").EnumerateArray());
        Assert.Contains("licensed places provider", body.GetProperty("note").GetString());
    }

    [Fact]
    public async Task With_a_provider_places_come_with_distances_and_a_rounded_position()
    {
        var fake = new FakePlaces();
        using var withProvider = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        var client = Client(withProvider);
        var idea = await IdeaId(client, "street food");

        var body = await Find(client, idea, lat: 17.412345, lng: 78.448765, city: "Hyderabad");

        Assert.True(body.GetProperty("available").GetBoolean());
        Assert.Equal("Fake Maps", body.GetProperty("provider").GetString());
        Assert.Equal("your location", body.GetProperty("near").GetString());
        var place = Assert.Single(body.GetProperty("places").EnumerateArray());
        Assert.InRange(place.GetProperty("distanceMeters").GetInt32(), 1, 200);
        Assert.Equal("street food", fake.Last!.TextQuery);
        Assert.Equal(17.412, fake.Last.Latitude); // rounded to ~100 m before leaving Scoutzo
        Assert.Equal(78.449, fake.Last.Longitude);

        var byCity = await Find(client, idea, city: "Hyderabad");
        Assert.Equal("Hyderabad", byCity.GetProperty("near").GetString());
        Assert.Equal(JsonValueKind.Null, byCity.GetProperty("places")[0].GetProperty("distanceMeters").ValueKind);
        Assert.Null(fake.Last.Latitude);

        var nowhere = await Find(client, idea);
        Assert.Empty(nowhere.GetProperty("places").EnumerateArray());
        Assert.Contains("Share your location", nowhere.GetProperty("note").GetString());

        var atHome = await Find(client, await IdeaId(client, "board game"), city: "Hyderabad");
        Assert.False(atHome.GetProperty("available").GetBoolean());

        // A chosen area is searched instead of the viewer's position, and filters reach the provider.
        var response = await client.PostAsJsonAsync("/api/discovery/places", new
        {
            experienceId = idea, country = "IN", city = "Hyderabad", area = "Gachibowli", latitude = 17.412, longitude = 78.449,
            openNow = true, minRating = 4, maxPriceLevel = 2,
        });
        var inArea = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Gachibowli, Hyderabad", inArea.GetProperty("near").GetString());
        Assert.Equal("Gachibowli, Hyderabad", fake.Last!.City);
        Assert.Null(fake.Last.Latitude);
        Assert.True(fake.Last.OpenNow);
        Assert.Equal(4, fake.Last.MinRating);
        Assert.Equal(2, fake.Last.MaxPriceLevel);
        Assert.Equal(JsonValueKind.Number, inArea.GetProperty("places")[0].GetProperty("distanceMeters").ValueKind); // distance still from the viewer

        // Photos come back as a URL to load straight away; unknown names are 404.
        var photo = await client.GetFromJsonAsync<JsonElement>("/api/discovery/places/photo?name=places/1/photos/a&maxWidth=400");
        Assert.Equal("https://photos.example/a?w=400", photo.GetProperty("uri").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/discovery/places/photo?name=places/2/photos/b")).StatusCode);

        // "More" details are a separate, on-demand call.
        var extras = await (await client.PostAsJsonAsync("/api/discovery/places/extras", new { placeId = "1" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("A busy chaat corner.", extras.GetProperty("summary").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/discovery/places/extras", new { placeId = "nope" })).StatusCode);
    }

    [Fact]
    public async Task Dinner_and_a_movie_pairs_a_close_restaurant_with_a_cinema_and_suggests_times()
    {
        var fake = new FakePlaces();
        using var withProvider = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        var client = Client(withProvider);
        var idea = await IdeaId(client, "dinner and a movie");

        var response = await client.PostAsJsonAsync("/api/discovery/combination",
            new { experienceId = idea, country = "IN", latitude = 17.41, longitude = 78.44, startTime = "19:00" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        var stops = Assert.Single(body.GetProperty("options").EnumerateArray()).GetProperty("stops").EnumerateArray().ToList();
        Assert.Equal(["Dinner", "Movie"], stops.Select(s => s.GetProperty("label").GetString()));
        Assert.Equal("Close Diner", stops[0].GetProperty("place").GetProperty("place").GetProperty("name").GetString()); // nearer beats slightly better-rated
        Assert.Equal("Cineplex One", stops[1].GetProperty("place").GetProperty("place").GetProperty("name").GetString());
        Assert.Equal("19:00", stops[0].GetProperty("startsAt").GetString());
        Assert.Equal("20:00", stops[0].GetProperty("endsAt").GetString());
        var leg = stops[1].GetProperty("travelFromPrevious");
        Assert.Equal("walk", leg.GetProperty("mode").GetString());
        Assert.Equal("20:15", stops[1].GetProperty("startsAt").GetString()); // 20:00 + a short walk, rounded to the quarter hour
        Assert.Contains("showtimes aren't confirmed", stops[1].GetProperty("timeNote").GetString());
        Assert.Contains(body.GetProperty("notes").EnumerateArray(), n => n.GetString()!.Contains("estimated"));

        // Two searches in all (cinemas, then restaurants around them), and the restaurant search is centred on the cinemas.
        Assert.Equal(2, fake.Queries.Count);
        Assert.Contains(fake.Queries, q => q.TextQuery == "restaurant" && q.Latitude == 17.413 && q.RadiusMeters == 1500);

        var single = await client.PostAsJsonAsync("/api/discovery/combination", new { experienceId = await IdeaId(client, "street food"), country = "IN", city = "Hyderabad" });
        Assert.False((await single.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task A_cuisine_narrows_restaurant_searches_only()
    {
        var fake = new FakePlaces();
        using var withProvider = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        var client = Client(withProvider);

        var view = await client.PostAsJsonAsync("/api/discovery/places",
            new { experienceId = await IdeaId(client, "dinner with a view"), country = "IN", city = "Hyderabad", cuisine = "South-Indian" });
        Assert.Equal(HttpStatusCode.OK, view.StatusCode);
        Assert.Equal("rooftop South Indian restaurant", fake.Last!.TextQuery);
        Assert.Equal("rooftop South Indian restaurant in Hyderabad", (await view.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("query").GetString());

        // Not a restaurant idea: the cuisine is ignored.
        (await client.PostAsJsonAsync("/api/discovery/places",
            new { experienceId = await IdeaId(client, "street food"), country = "IN", city = "Hyderabad", cuisine = "chinese" })).EnsureSuccessStatusCode();
        Assert.Equal("street food", fake.Last.TextQuery);

        // Combinations: only the restaurant step changes.
        fake.Queries.Clear();
        (await client.PostAsJsonAsync("/api/discovery/combination", new
        {
            experienceId = await IdeaId(client, "dinner and a movie"), country = "IN", latitude = 17.41, longitude = 78.44, startTime = "19:00", cuisine = "biryani",
        })).EnsureSuccessStatusCode();
        Assert.Equal(["movie theater", "biryani restaurant"], fake.Queries.Select(q => q.TextQuery));

        var unknown = await client.PostAsJsonAsync("/api/discovery/places",
            new { experienceId = await IdeaId(client, "dinner with a view"), country = "IN", city = "Hyderabad", cuisine = "martian" });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
    }

    [Fact]
    public async Task A_combination_step_searches_that_steps_places()
    {
        var fake = new FakePlaces();
        using var withProvider = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        var client = Client(withProvider);
        var idea = await IdeaId(client, "market morning");

        (await client.PostAsJsonAsync("/api/discovery/places", new { experienceId = idea, country = "IN", city = "Hyderabad" })).EnsureSuccessStatusCode();
        Assert.Equal("farmers market", fake.Last!.TextQuery);

        var brunch = await client.PostAsJsonAsync("/api/discovery/places", new { experienceId = idea, country = "IN", city = "Hyderabad", step = 1, cuisine = "south-indian" });
        Assert.Equal(HttpStatusCode.OK, brunch.StatusCode);
        Assert.Equal("brunch South Indian restaurant", fake.Last.TextQuery);

        var missing = await (await client.PostAsJsonAsync("/api/discovery/places", new { experienceId = idea, country = "IN", city = "Hyderabad", step = 5 }))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(missing.GetProperty("available").GetBoolean());
        Assert.Equal(2, fake.Queries.Count);
    }

    [Theory]
    [InlineData("restaurants", "South Indian restaurants")]
    [InlineData("rooftop restaurant", "rooftop South Indian restaurant")]
    [InlineData("Brunch Restaurant", "Brunch South Indian Restaurant")]
    [InlineData("dessert shop", "dessert shop")]
    [InlineData("movie theater", "movie theater")]
    public void Cuisine_goes_before_the_word_restaurant(string search, string expected) =>
        Assert.Equal(expected, CuisineSearch.Apply(search, new Scoutzo.Modules.Experiences.Contracts.CuisineItem("south-indian", "South Indian", "South Indian")));

    [Fact]
    public void Travel_is_a_walk_when_close_and_a_drive_with_buffer_when_far()
    {
        var a = new PlaceCandidate("x", "a", "A", null, null, 17.400, 78.400, null, null, null, AvailabilityStatus.Unknown, [], null, [], [], "u", null, DateTimeOffset.UtcNow);
        var near = a with { ExternalId = "b", Latitude = 17.405 };  // ~550 m
        var far = a with { ExternalId = "c", Latitude = 17.450 };   // ~5.5 km

        Assert.Equal("walk", EveningPlanManager.Travel(a, near).Mode);
        Assert.InRange(EveningPlanManager.Travel(a, near).Minutes, 7, 9);
        var drive = EveningPlanManager.Travel(a, far);
        Assert.Equal("drive", drive.Mode);
        Assert.InRange(drive.Minutes, 25, 28); // ~16 min at city speed + 10 min buffer
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "experienceId": "00000000-0000-0000-0000-000000000000" }""")]
    [InlineData("""{ "experienceId": "d8047be0-9eba-5f93-9032-91d44deb6c47", "latitude": 17.4 }""")]
    [InlineData("""{ "experienceId": "d8047be0-9eba-5f93-9032-91d44deb6c47", "latitude": 95, "longitude": 10 }""")]
    [InlineData("""{ "experienceId": "d8047be0-9eba-5f93-9032-91d44deb6c47", "country": "GB" }""")]
    [InlineData("""{ "experienceId": "d8047be0-9eba-5f93-9032-91d44deb6c47", "limit": 50 }""")]
    [InlineData("""{ "experienceId": "d8047be0-9eba-5f93-9032-91d44deb6c47", "step": -1 }""")]
    public async Task Invalid_requests_are_400(string json)
    {
        var response = await Client(factory).PostAsync("/api/discovery/places", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_idea_is_404()
    {
        var response = await Client(factory).PostAsJsonAsync("/api/discovery/places", new { experienceId = Guid.NewGuid(), city = "Hyderabad" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static HttpClient Client(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static async Task<Guid> IdeaId(HttpClient client, string q) =>
        (await client.GetFromJsonAsync<JsonElement>($"/api/experiences?q={Uri.EscapeDataString(q)}")).GetProperty("items")[0].GetProperty("id").GetGuid();

    private static async Task<JsonElement> Find(HttpClient client, Guid idea, double? lat = null, double? lng = null, string? city = null)
    {
        var response = await client.PostAsJsonAsync("/api/discovery/places", new { experienceId = idea, country = "IN", city, latitude = lat, longitude = lng });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private sealed class FakePlaces : IPlacesProvider
    {
        public List<PlaceQuery> Queries { get; } = [];

        public PlaceQuery? Last => Queries.LastOrDefault();

        public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new PlacesProviderStatus(true, "Fake Maps"));

        public async Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) =>
            new(await SearchAsync(query, cancellationToken), null);

        public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken)
        {
            lock (Queries)
            {
                Queries.Add(query);
            }

            IReadOnlyList<PlaceCandidate> result = query.TextQuery switch
            {
                "movie theater" => [Place("c1", "Cineplex One", "Movie theater", 17.4130, 78.4490)],
                "restaurant" =>
                [
                    Place("r1", "Close Diner", "Restaurant", 17.4150, 78.4490, rating: 4.5, count: 900), // ~220 m from the cinema
                    Place("r2", "Far Grill", "Restaurant", 17.4400, 78.4490, rating: 4.6, count: 900),  // ~3 km away
                ],
                _ => [Place("1", "Corner Chaat", "Snack Bar", 17.4130, 78.4490)],
            };
            return Task.FromResult(result);
        }

        public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) =>
            Task.FromResult<PlaceExtras?>(externalId == "1"
                ? new PlaceExtras("A busy chaat corner.", null, null, [new PlaceFeatureGroup("Service", ["Takeaway"])], [], null, null, null, null)
                : null);

        public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) => Task.FromResult<PlaceCandidate?>(null);

        public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) =>
            Task.FromResult<PlaceCity?>(city.Equals("Nowhere", StringComparison.OrdinalIgnoreCase) ? null : new PlaceCity("city-" + city.ToLowerInvariant(), city, 33.0462, -96.9942));

        public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(photoName == "places/1/photos/a" ? $"https://photos.example/a?w={maxWidth}" : null);

        private static PlaceCandidate Place(string id, string name, string category, double lat, double lng, double rating = 4.2, int count = 210) =>
            new("fake", id, name, category, "Somewhere", lat, lng, rating, count, 1, AvailabilityStatus.Unknown, [], null, [], [],
                $"https://maps.example/{id}", null, DateTimeOffset.UtcNow, new PlacePhoto("places/1/photos/a", "Photographer", null));
    }

    private sealed class RecordingHandler(string response) : HttpMessageHandler
    {
        public HttpRequestMessage? Last { get; private set; }

        public JsonElement? LastBody { get; private set; }

        public int Count { get; private set; }

        public void Reset() => Last = null;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request;
            Count++;
            if (request.Content is null)
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response, System.Text.Encoding.UTF8, "application/json") };
            }

            if (!request.RequestUri!.IsAbsoluteUri || request.RequestUri.Scheme != "https")
            {
                throw new NotSupportedException($"The '{request.RequestUri.Scheme}' scheme is not supported.");
            }

            LastBody = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response, System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
