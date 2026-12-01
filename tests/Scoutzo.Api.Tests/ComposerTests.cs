using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests;

/// <summary>The experience composer (Dynamic Experience spec §16 and acceptance tests) with controlled providers.</summary>
public class ComposerTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    // Monday 2026-11-23, 22:00 UTC = 16:00 in Dallas.
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 22, 0, 0, TimeSpan.Zero);
    private static readonly OpeningPeriod[] Evenings = [.. Enumerable.Range(0, 7).Select(d => new OpeningPeriod(d, "11:00", d, "23:00"))];
    private static readonly OpeningPeriod[] ClosesAtSeven = [.. Enumerable.Range(0, 7).Select(d => new OpeningPeriod(d, "09:00", d, "19:00"))];

    [Fact]
    public async Task Venues_follow_each_other_open_for_their_whole_slot_with_travel_between()
    {
        var places = new Places
        {
            ["bowling"] = [Place("lanes-closed", "Closed Lanes", 33.050, -97.000, 4.9, ClosesAtSeven), Place("lanes", "Open Lanes", 33.047, -96.995, 4.2, Evenings)],
            ["restaurant"] = [Place("cafe", "Corner Cafe", 33.048, -96.996, 4.6, Evenings, priceLevel: 1)],
        };
        var client = Client(places, routing: new RoutingWeatherTests.FakeRouting(new RouteEstimate(900, 360, null, true, "HERE", Now)));

        var body = await Generate(client, new { templateSlug = "activity-then-food", country = "US", region = "TX", city = "Lewisville", timeZone = "America/Chicago", start = "18:00" });

        Assert.Equal("ready", body.GetProperty("status").GetString());
        var best = body.GetProperty("candidates")[0];
        var steps = best.GetProperty("steps").EnumerateArray().ToList();
        // Closed Lanes shuts at 7 pm, before an 18:00–19:30 game ends: skipped for Open Lanes.
        Assert.Equal(["Open Lanes", "Corner Cafe"], steps.Select(st => st.GetProperty("place").GetProperty("name").GetString()));
        Assert.Equal(("2026-11-23T18:00", "2026-11-23T19:30"), (steps[0].GetProperty("start").GetString(), steps[0].GetProperty("end").GetString()));
        // 6-minute drive from HERE + 10-minute travel buffer, rounded up to 5 minutes.
        var leg = Assert.Single(best.GetProperty("legs").EnumerateArray());
        Assert.Equal(("HERE", 6, 10), (leg.GetProperty("source").GetString(), leg.GetProperty("minutes").GetInt32(), leg.GetProperty("bufferMinutes").GetInt32()));
        Assert.Equal("2026-11-23T19:50", steps[1].GetProperty("start").GetString());
        Assert.False(best.GetProperty("cost").GetProperty("complete").GetBoolean());
        Assert.Equal(JsonValueKind.Null, best.GetProperty("cost").GetProperty("min").ValueKind);
    }

    [Fact]
    public async Task Outdoor_steps_after_sunset_or_in_rain_are_warned_and_unknown_hours_and_budget_are_flagged()
    {
        var places = new Places
        {
            ["dessert"] = [Place("sweets", "Sweets", 33.047, -96.995, 4.5, null)], // no hours listed
            ["park"] = [Place("park", "Lake Park", 33.049, -96.997, 4.7, Evenings)],
        };
        var forecast = new WeatherForecast("WeatherAPI.com", null, "America/Chicago",
            [new WeatherDay("2026-11-23", "07:05", "17:22", 12, 6, 70, "Rain")],
            [new WeatherHour(Now, "2026-11-23T18:00", 9, 80, 10, "Rain", false), new WeatherHour(Now.AddHours(1), "2026-11-23T19:00", 9, 75, 10, "Rain", false)],
            [], 1, Now);
        var client = Client(places, weather: new RoutingWeatherTests.FakeWeather(forecast));

        var body = await Generate(client, new { templateSlug = "dessert-and-a-walk", country = "US", city = "Lewisville", timeZone = "America/Chicago", start = "18:00", budget = 30 });

        var best = body.GetProperty("candidates")[0];
        Assert.Equal("partial", best.GetProperty("status").GetString());
        var warnings = best.GetProperty("warnings").EnumerateArray().Select(w => w.GetString()!).ToList();
        Assert.Contains(warnings, w => w.StartsWith("Sweets: opening hours aren't listed"));
        Assert.Contains(warnings, w => w.Contains("ends after sunset"));
        Assert.Contains(warnings, w => w.StartsWith("Rain likely during the walk"));
        Assert.Contains(warnings, w => w.Contains("can't confirm this fits your budget"));
        Assert.Contains(warnings, w => w.Contains("estimates from distance")); // no routing provider here
        Assert.Equal(9, best.GetProperty("weather").GetProperty("temperatureC").GetDouble());
    }

    [Fact]
    public async Task Dinner_is_timed_backwards_from_a_real_screening_and_dessert_follows_if_open()
    {
        var places = new Places
        {
            ["restaurant"] = [Place("diner", "Diner", 32.9690, -97.0400, 4.4, Evenings)],
            ["dessert"] = [Place("late-sweets", "Late Sweets", 32.9692, -97.0405, 4.6, [.. Enumerable.Range(0, 7).Select(d => new OpeningPeriod(d, "12:00", (d + 1) % 7, "01:00"))])],
        };
        var showtimes = new Showtimes(new ShowtimeResult("MovieGlu", null, false, "42",
        [
            new("c1", "Grapevine Mills", "3150 Grapevine Mills Pkwy", "Grapevine", 32.9688, -97.0410,
                [new ProviderScreeningFormat("IMAX", [new ProviderScreening("17:00", "19:30"), new ProviderScreening("19:15", "21:30")])]),
        ], Now));
        var client = Client(places, showtimes: showtimes, screenings: true,
            routing: new RoutingWeatherTests.FakeRouting(new RouteEstimate(1200, 600, null, true, "HERE", Now)));
        var movie = await FirstMovieAsync(client);

        var body = await Generate(client, new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", timeZone = "America/Chicago", start = "17:00", titleId = movie });

        var steps = body.GetProperty("candidates")[0].GetProperty("steps").EnumerateArray().ToList();
        // 17:00 is too soon for dinner first; 19:15 show − 15 min buffer − 10 min (HERE) → dinner ends 18:50, starts 17:35.
        Assert.Equal(("2026-11-23T17:35", "2026-11-23T18:50"), (steps[0].GetProperty("start").GetString(), steps[0].GetProperty("end").GetString()));
        Assert.Equal(("19:15", "IMAX", "42", "c1"), (steps[1].GetProperty("screening").GetProperty("start").GetString(),
            steps[1].GetProperty("screening").GetProperty("format").GetString(), steps[1].GetProperty("screening").GetProperty("filmId").GetString(),
            steps[1].GetProperty("screening").GetProperty("cinemaId").GetString()));
        Assert.Equal("2026-11-23T21:30", steps[1].GetProperty("end").GetString());
        Assert.True(steps[2].GetProperty("included").GetBoolean()); // open until 1 am
        Assert.Equal("Late Sweets", steps[2].GetProperty("place").GetProperty("name").GetString());
    }

    [Fact]
    public async Task Without_showtimes_dinner_and_a_movie_is_an_idea_with_no_times()
    {
        var places = new Places
        {
            ["restaurant"] = [Place("diner", "Diner", 33.047, -96.995, 4.4, Evenings)],
            ["movie theater"] = [Place("cinema", "Cinema", 33.048, -96.996, 4.2, Evenings)],
            ["dessert"] = [],
        };
        var client = Client(places, screenings: false);

        var body = await Generate(client, new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", timeZone = "America/Chicago", start = "18:00" });

        Assert.Equal("ideaOnly", body.GetProperty("status").GetString());
        Assert.Equal(["screenings"], body.GetProperty("missing").EnumerateArray().Select(m => m.GetString()));
        var steps = body.GetProperty("candidates")[0].GetProperty("steps").EnumerateArray().ToList();
        Assert.All(steps, st => Assert.Equal(JsonValueKind.Null, st.GetProperty("start").ValueKind));
        Assert.Equal(JsonValueKind.Null, steps[1].GetProperty("screening").ValueKind);
    }

    [Fact]
    public async Task A_night_in_picks_films_streaming_in_the_country_included_ones_first()
    {
        var feed = new FakeWatchProviderFeed();
        feed.Listings["movie:579974"] = FakeWatchProviderFeed.Listing(("US", "8", "Netflix", WatchOfferKind.Subscription), ("IN", "8", "Netflix", WatchOfferKind.Subscription));
        feed.Listings["movie:603"] = FakeWatchProviderFeed.Listing(("US", "2", "Apple TV", WatchOfferKind.Rent));
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IWatchProviderFeed>(feed);
            s.AddSingleton<TimeProvider>(new MovableTime(Now));
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");

        var body = await Generate(client, new
        {
            templateSlug = "at-home-movie-night", country = "US", timeZone = "America/Chicago", date = "2026-11-24", start = "19:00", language = "te",
        });
        Assert.Equal("ready", body.GetProperty("status").GetString());
        Assert.Empty(body.GetProperty("missing").EnumerateArray());
        var candidates = body.GetProperty("candidates").EnumerateArray().ToList();
        Assert.Equal(2, candidates.Count); // HIT has no TMDB id, so the feed can't place it
        var best = candidates[0];
        Assert.Equal("Best match", best.GetProperty("label").GetString());
        var steps = best.GetProperty("steps").EnumerateArray().ToList();
        Assert.Equal(["snacks", "movie"], steps.Select(st => st.GetProperty("key").GetString()));
        Assert.Equal("2026-11-24T19:00", steps[0].GetProperty("start").GetString());
        Assert.Equal("2026-11-24T19:20", steps[1].GetProperty("start").GetString());
        Assert.Equal("2026-11-24T22:27", steps[1].GetProperty("end").GetString()); // RRR runs 187 minutes
        var film = steps[1].GetProperty("streaming");
        Assert.Equal("RRR", film.GetProperty("title").GetString());
        Assert.Equal("Netflix", film.GetProperty("offers")[0].GetProperty("provider").GetString());
        Assert.Equal("subscription", film.GetProperty("offers")[0].GetProperty("access").GetString());
        Assert.Contains("Streaming in US on Netflix", best.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()));
        Assert.Contains("In your language", best.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(JsonValueKind.Null, best.GetProperty("weather").ValueKind);
        Assert.Empty(best.GetProperty("legs").EnumerateArray());

        var rentOnly = candidates[1];
        Assert.Equal("The Matrix", rentOnly.GetProperty("steps")[1].GetProperty("streaming").GetProperty("title").GetString());
        Assert.Equal("partial", rentOnly.GetProperty("status").GetString());
        Assert.Contains(rentOnly.GetProperty("warnings").EnumerateArray(), w => w.GetString()!.Contains("rent or buy", StringComparison.Ordinal));

        // A film asked for by id that isn't streaming here says so; a genre with nothing streaming suggests another.
        var matrix = (await client.GetFromJsonAsync<JsonElement>("/api/catalog/items?q=Matrix")).GetProperty("items")[0].GetProperty("id").GetString();
        var india = await Generate(client, new { templateSlug = "at-home-movie-night", country = "IN", timeZone = "Asia/Kolkata", date = "2026-11-24", titleId = matrix });
        Assert.Equal("ideaOnly", india.GetProperty("status").GetString());
        Assert.Equal("The Matrix isn't streaming in IN right now, as far as JustWatch knows.", india.GetProperty("note").GetString());
        var comedy = await Generate(client, new { templateSlug = "at-home-movie-night", country = "US", date = "2026-11-24", genre = "comedy" });
        Assert.Empty(comedy.GetProperty("candidates").EnumerateArray());
        Assert.Equal(["streaming"], comedy.GetProperty("missing").EnumerateArray().Select(m => m.GetString()));
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/discovery/generate",
            new { templateSlug = "at-home-movie-night", country = "US", language = "Telugu" })).StatusCode);
    }

    [Fact]
    public async Task A_night_in_leads_with_films_on_the_viewers_own_services()
    {
        var feed = new FakeWatchProviderFeed();
        feed.Listings["movie:579974"] = FakeWatchProviderFeed.Listing(("US", "15", "Hulu", WatchOfferKind.Subscription));
        feed.Listings["movie:603"] = FakeWatchProviderFeed.Listing(("US", "15", "Hulu", WatchOfferKind.Subscription), ("US", "8", "Netflix", WatchOfferKind.Subscription));
        var user = Guid.NewGuid();
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IWatchProviderFeed>(feed);
            s.AddSingleton<TimeProvider>(new MovableTime(Now));
            s.AddScoped<Scoutzo.BuildingBlocks.Security.ICurrentUser>(_ => new SignedIn(user));
            s.AddScoped<Scoutzo.Modules.Users.Contracts.IUserPreferencesQueries>(_ => new SavedServices(user, ["8"]));
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");

        // Telugu first would put RRR first; the viewer has Netflix, so The Matrix (on Netflix) leads.
        var body = await Generate(client, new
        {
            templateSlug = "at-home-movie-night", country = "US", timeZone = "America/Chicago", date = "2026-11-24", start = "19:00", language = "te",
        });
        var best = body.GetProperty("candidates")[0];
        var film = best.GetProperty("steps")[1].GetProperty("streaming");
        Assert.Equal("The Matrix", film.GetProperty("title").GetString());
        var first = film.GetProperty("offers")[0];
        Assert.Equal("Netflix", first.GetProperty("provider").GetString());
        Assert.True(first.GetProperty("yours").GetBoolean());
        Assert.False(film.GetProperty("offers")[1].GetProperty("yours").GetBoolean());
        Assert.Contains("On your Netflix", best.GetProperty("reasons").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal("RRR", body.GetProperty("candidates")[1].GetProperty("steps")[1].GetProperty("streaming").GetProperty("title").GetString());
    }

    private sealed class SignedIn(Guid id) : Scoutzo.BuildingBlocks.Security.ICurrentUser
    {
        public bool IsAuthenticated => true;

        public Guid? UserId => id;

        public Guid RequiredUserId => id;
    }

    private sealed class SavedServices(Guid user, string[] services) : Scoutzo.Modules.Users.Contracts.IUserPreferencesQueries
    {
        public Task<Scoutzo.Modules.Users.Contracts.UserPreferencesSnapshot?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<Scoutzo.Modules.Users.Contracts.UserPreferencesSnapshot?>(
                userId == user ? new([], [], [], [], services) : null);
    }

    [Fact]
    public async Task Requests_are_checked_and_late_or_far_plans_explained()
    {
        var client = Client(new Places());

        var late = await Generate(client, new { templateSlug = "market-and-brunch", country = "US", city = "Lewisville", timeZone = "America/Chicago" });
        Assert.Contains("too late", late.GetProperty("note").GetString());
        var far = await Generate(client, new { templateSlug = "activity-then-food", country = "US", city = "Lewisville", date = "2026-12-20" });
        Assert.Contains("next 6 days", far.GetProperty("note").GetString());
        var home = await Generate(client, new { templateSlug = "at-home-movie-night", country = "US", city = "Lewisville" });
        Assert.Equal(["streaming"], home.GetProperty("missing").EnumerateArray().Select(m => m.GetString()));

        foreach (var bad in new object[]
        {
            new { templateSlug = "skydiving", country = "US" },
            new { templateSlug = "activity-then-food", country = "US", start = "6pm" },
            new { templateSlug = "activity-then-food", country = "US", partySize = 50 },
            new { templateSlug = "activity-then-food", country = "US", budget = -1 },
            new { templateSlug = "activity-then-food", country = "US", cuisine = "martian" },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/discovery/generate", bad)).StatusCode);
        }
    }

    [Fact]
    public async Task Replacing_dinner_keeps_the_movie_and_retimes_dinner_to_reach_it()
    {
        var closesAtSix = Enumerable.Range(0, 7).Select(d => new OpeningPeriod(d, "11:00", d, "18:00")).ToArray();
        var places = new Places
        {
            ["restaurant"] =
            [
                Place("diner", "Diner", 32.9690, -97.0400, 4.4, Evenings),
                Place("early", "Early Kitchen", 32.9689, -97.0402, 4.9, closesAtSix),
                Place("bistro", "Bistro", 32.9691, -97.0403, 4.5, Evenings),
            ],
        };
        var client = Client(places, routing: new RoutingWeatherTests.FakeRouting(new RouteEstimate(1200, 600, null, true, "HERE", Now)));

        var body = await Replace(client, new
        {
            templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", timeZone = "America/Chicago", stepKey = "dinner",
            stops = new object[]
            {
                new { key = "dinner", start = "2026-11-23T17:35", end = "2026-11-23T18:50", placeId = "diner", latitude = 32.9690, longitude = -97.0400 },
                new { key = "movie", start = "2026-11-23T19:15", end = "2026-11-23T21:30", latitude = 32.9688, longitude = -97.0410 },
            },
        });

        // The current venue is left out, Early Kitchen closes at 6 pm (before dinner ends): only Bistro fits.
        var alt = Assert.Single(body.GetProperty("alternatives").EnumerateArray());
        var step = alt.GetProperty("step");
        Assert.Equal("Bistro", step.GetProperty("place").GetProperty("name").GetString());
        // The 19:15 show stays: − 15 min arrival buffer − 10 min (HERE) → dinner ends 18:50, the same 75 minutes long.
        Assert.Equal(("2026-11-23T17:35", "2026-11-23T18:50"), (step.GetProperty("start").GetString(), step.GetProperty("end").GetString()));
        Assert.Equal(("dinner", "movie", 15), (alt.GetProperty("legOut").GetProperty("from").GetString(), alt.GetProperty("legOut").GetProperty("to").GetString(),
            alt.GetProperty("legOut").GetProperty("bufferMinutes").GetInt32()));
        Assert.Equal(JsonValueKind.Null, alt.GetProperty("legIn").ValueKind);
    }

    [Fact]
    public async Task Replacing_or_adding_a_later_step_starts_after_the_locked_one_plus_travel()
    {
        var places = new Places
        {
            ["restaurant"] = [Place("cafe", "Corner Cafe", 33.048, -96.996, 4.6, Evenings), Place("bistro", "Bistro", 33.049, -96.997, 4.5, Evenings)],
            ["dessert"] = [Place("sweets", "Sweets", 33.048, -96.995, 4.7, Evenings), Place("late", "Late Sweets", 33.047, -96.996, 4.2,
                [.. Enumerable.Range(0, 7).Select(d => new OpeningPeriod(d, "12:00", (d + 1) % 7, "01:00"))])],
        };
        var client = Client(places, routing: new RoutingWeatherTests.FakeRouting(new RouteEstimate(900, 360, null, true, "HERE", Now)));

        var food = await Replace(client, new
        {
            templateSlug = "activity-then-food", country = "US", city = "Lewisville", timeZone = "America/Chicago", stepKey = "food",
            exclude = new[] { "bistro-old" },
            stops = new object[]
            {
                new { key = "activity", start = "2026-11-23T18:00", end = "2026-11-23T19:30", placeId = "lanes", latitude = 33.047, longitude = -96.995 },
                new { key = "food", start = "2026-11-23T19:50", end = "2026-11-23T20:50", placeId = "cafe", latitude = 33.048, longitude = -96.996 },
            },
        });
        var bistro = Assert.Single(food.GetProperty("alternatives").EnumerateArray()).GetProperty("step");
        // 19:30 + 6 min drive + 10 min buffer → 19:50, for the same hour.
        Assert.Equal(("Bistro", "2026-11-23T19:50", "2026-11-23T20:50"), (bistro.GetProperty("place").GetProperty("name").GetString(),
            bistro.GetProperty("start").GetString(), bistro.GetProperty("end").GetString()));

        // A skipped optional step (dessert after a film ending 22:40): only somewhere open past 23:00 fits.
        var dessert = await Replace(client, new
        {
            templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", timeZone = "America/Chicago", stepKey = "dessert",
            stops = new object[]
            {
                new { key = "dinner", start = "2026-11-23T18:00", end = "2026-11-23T19:15", placeId = "diner", latitude = 33.046, longitude = -96.994 },
                new { key = "movie", start = "2026-11-23T19:40", end = "2026-11-23T22:40", latitude = 33.047, longitude = -96.995 },
            },
        });
        var late = Assert.Single(dessert.GetProperty("alternatives").EnumerateArray()).GetProperty("step");
        Assert.Equal(("Late Sweets", "2026-11-23T23:00"), (late.GetProperty("place").GetProperty("name").GetString(), late.GetProperty("start").GetString()));
    }

    [Fact]
    public async Task Replace_requests_are_checked_and_an_empty_answer_says_why()
    {
        var client = Client(new Places());
        var stops = new object[]
        {
            new { key = "dinner", start = "2026-11-23T17:35", end = "2026-11-23T18:50", latitude = 32.969, longitude = -97.04 },
            new { key = "movie", start = "2026-11-23T19:15", end = "2026-11-23T21:30", latitude = 32.969, longitude = -97.04 },
        };
        foreach (var bad in new object[]
        {
            new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", stepKey = "movie", stops },
            new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", stepKey = "dinner", stops = Array.Empty<object>() },
            new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", stepKey = "dinner",
                stops = new object[] { new { key = "movie", start = "7pm", end = "2026-11-23T21:30", latitude = 32.969, longitude = -97.04 } } },
            new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", stepKey = "dinner", stops = new object[] { new { key = "popcorn" } } },
        })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/discovery/replace-step", bad)).StatusCode);
        }

        var none = await Replace(client, new { templateSlug = "dinner-and-a-movie", country = "US", city = "Lewisville", timeZone = "America/Chicago", stepKey = "dinner", stops });
        Assert.Empty(none.GetProperty("alternatives").EnumerateArray());
        Assert.Contains("No dinner places", none.GetProperty("note").GetString());
    }

    private static async Task<JsonElement> Replace(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/discovery/replace-step", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static PlaceCandidate Place(string id, string name, double lat, double lng, double rating, OpeningPeriod[]? hours, int? priceLevel = null) =>
        new("google", id, name, "Venue", "Somewhere", lat, lng, rating, 100, priceLevel, AvailabilityStatus.Unknown, [], null, [], [],
            $"https://maps.example/{id}", null, Now, null, hours);

    private HttpClient Client(Places places, IShowtimeProvider? showtimes = null, bool screenings = false, IRoutingProvider? routing = null,
        IWeatherProvider? weather = null)
    {
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddScoped<IPlacesProvider>(_ => places);
            s.AddScoped<IShowtimeProvider>(_ => showtimes ?? new Showtimes(null));
            s.AddScoped<IRoutingProvider>(_ => routing ?? new RoutingWeatherTests.FakeRouting(null));
            s.AddScoped<IWeatherProvider>(_ => weather ?? new RoutingWeatherTests.FakeWeather(null));
            s.AddScoped<ILiveDataCoverage>(_ => new Coverage(screenings));
            s.AddSingleton<TimeProvider>(new MovableTime(Now));
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static async Task<JsonElement> Generate(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/discovery/generate", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string> FirstMovieAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/catalog/items?kind=movie&pageSize=1")).GetProperty("items")[0].GetProperty("id").GetString()!;

    /// <summary>Places by the first configured keyword found in the search phrase; a city lookup always finds Lewisville.</summary>
    private sealed class Places : Dictionary<string, PlaceCandidate[]>, IPlacesProvider
    {
        public Task<PlacesProviderStatus> GetStatusAsync(CancellationToken cancellationToken) => Task.FromResult(new PlacesProviderStatus(true, "Google Maps"));

        public async Task<PlacePage> SearchPageAsync(PlaceQuery query, string? cursor, CancellationToken cancellationToken) =>
            new(await SearchAsync(query, cancellationToken), null);

        public Task<IReadOnlyList<PlaceCandidate>> SearchAsync(PlaceQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<PlaceCandidate>>(this.FirstOrDefault(p => query.TextQuery.Contains(p.Key, StringComparison.OrdinalIgnoreCase)).Value ?? []);

        public Task<PlaceExtras?> GetExtrasAsync(string externalId, CancellationToken cancellationToken) => Task.FromResult<PlaceExtras?>(null);

        public Task<PlaceCandidate?> GetPlaceAsync(string externalId, CancellationToken cancellationToken) => Task.FromResult<PlaceCandidate?>(null);

        public Task<PlaceCity?> FindCityAsync(string country, string? region, string city, CancellationToken cancellationToken) =>
            Task.FromResult<PlaceCity?>(new PlaceCity("city-lewisville", city, 33.0462, -96.9942));

        public Task<string?> GetPhotoUriAsync(string photoName, int maxWidth, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }

    private sealed class Showtimes(ShowtimeResult? result) : IShowtimeProvider
    {
        public Task<ShowtimeResult?> SearchAsync(ShowtimeQuery query, CancellationToken cancellationToken) => Task.FromResult(result);

        public Task<NowShowingResult?> NowShowingAsync(string country, double latitude, double longitude, CancellationToken cancellationToken) =>
            Task.FromResult<NowShowingResult?>(null);

        public Task<BookingLinkResult?> GetBookingLinkAsync(BookingLinkQuery query, CancellationToken cancellationToken) => Task.FromResult<BookingLinkResult?>(null);
    }

    private sealed class Coverage(bool screenings) : ILiveDataCoverage
    {
        public Task<LiveDataCoverage> GetCoverageAsync(string country, CancellationToken cancellationToken) =>
            Task.FromResult(new LiveDataCoverage(country, [.. Enum.GetValues<LiveDataCapability>().Select(c =>
                new LiveDataSupport(c, c != LiveDataCapability.Showtimes || screenings, "Fake", null))]));
    }
}
