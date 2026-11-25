using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.MovieGlu;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Scoutzo.Api.Tests;

/// <summary>Showtimes near you (provider spec v1.1 §3, §11): MovieGlu's adapter and the Discovery endpoints, never live calls.</summary>
public class ShowtimesTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    // 2026-11-23 18:00 in Hyderabad.
    private static readonly DateTimeOffset Evening = new(2026, 11, 23, 12, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task MovieGlu_matches_by_imdb_id_sends_its_headers_and_reads_showtimes_per_format()
    {
        var http = new ScriptedHandler();
        http.Respond("filmsNowShowing", """{"films":[{"film_id":7,"imdb_title_id":"tt0000007","film_name":"Other"},{"film_id":42,"imdb_title_id":"tt3659388","film_name":"The Martian"}]}""");
        http.Respond("filmShowTimes", """
            {"cinemas":[{"cinema_id":10636,"cinema_name":"Cinema 6","address":"Jetty","city":"city","lat":17.44,"lng":78.38,
              "showings":{"Standard":{"times":[{"start_time":"16:20","end_time":"18:34"},{"start_time":"bad"}]},"IMAX":{"times":[]}}}]}
            """);
        var client = MovieGlu(http, sandbox: false);

        var result = await client.SearchAsync(new ShowtimeQuery("US", "tt3659388", "The Martian", new DateOnly(2026, 11, 23), 32.7812, -96.8011, 10), default);

        Assert.Equal("42", result.FilmId);
        var cinema = Assert.Single(result.Cinemas);
        Assert.Equal(("10636", "Cinema 6", "Jetty", (string?)null), (cinema.CinemaId, cinema.Name, cinema.Address, cinema.City));
        var format = Assert.Single(cinema.Formats);
        Assert.Equal("Standard", format.Name);
        Assert.Equal(new ProviderScreening("16:20", "18:34"), Assert.Single(format.Screenings));

        var request = http.Requests[1];
        Assert.Equal("filmShowTimes/?film_id=42&date=2026-11-23&n=10", request.PathAndQuery.TrimStart('/'));
        Assert.Equal("SCOU", request.Headers["client"]);
        Assert.Equal("us-key", request.Headers["x-api-key"]);
        Assert.Equal("Basic us", request.Headers["authorization"]);
        Assert.Equal("US", request.Headers["territory"]);
        Assert.Equal("v201", request.Headers["api-version"]);
        Assert.Equal("32.8;-96.8", request.Headers["geolocation"]);
        Assert.Equal("2026-11-23T12:30:00.000Z", request.Headers["device-datetime"]);

        // Cached: asking again makes no new requests (quota).
        await client.SearchAsync(new ShowtimeQuery("US", "tt3659388", "The Martian", new DateOnly(2026, 11, 23), 32.79, -96.81, 10), default);
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task A_limited_release_missing_from_now_showing_is_found_by_title_search_and_imdb_id()
    {
        var http = new ScriptedHandler();
        http.Respond("filmsNowShowing", """{"films":[{"film_id":382489,"imdb_title_id":"tt1","film_name":"Clayface"}]}""");
        http.Respond("filmLiveSearch", """{"films":[{"film_id":409966,"imdb_title_id":"tt0","film_name":"Aakasamlo Oka Tara"},{"film_id":409965,"imdb_title_id":"tt33044571","film_name":"Aakasamlo Oka Tara"}]}""");
        http.Respond("filmShowTimes", """{"cinemas":[{"cinema_id":3317,"cinema_name":"Cinemark Lewisville and XD","lat":33.03,"lng":-97.0,"showings":{"Standard":{"times":[{"start_time":"16:55"},{"start_time":"23:25"}]}}}]}""");
        var client = MovieGlu(http, sandbox: false);

        var result = await client.SearchAsync(new ShowtimeQuery("US", "tt33044571", "Aakasamlo Oka Tara", new DateOnly(2026, 11, 23), 33.046, -96.994, 10), default);

        Assert.Equal("409965", result.FilmId);
        Assert.Equal("Cinemark Lewisville and XD", Assert.Single(result.Cinemas).Name);
        Assert.Equal("filmLiveSearch/?query=Aakasamlo%20Oka%20Tara&n=10", http.Requests[1].PathAndQuery.TrimStart('/'));
        Assert.Contains("film_id=409965", http.Requests[2].PathAndQuery);
    }

    [Fact]
    public async Task MovieGlu_sandbox_uses_its_territory_and_test_location_and_204_means_not_showing()
    {
        var http = new ScriptedHandler();
        http.Respond("filmsNowShowing", null, HttpStatusCode.NoContent);
        http.Respond("filmLiveSearch", null, HttpStatusCode.NoContent);
        var client = MovieGlu(http, sandbox: true);

        Assert.True(client.IsConfiguredFor("IN"));
        var result = await client.SearchAsync(new ShowtimeQuery("IN", "tt1", "Jailer 2", new DateOnly(2026, 11, 23), 17.4, 78.4, 10), default);

        Assert.True(result.IsTestData);
        Assert.Null(result.FilmId);
        Assert.Empty(result.Cinemas);
        Assert.Equal("XX", http.Requests[0].Headers["territory"]);
        Assert.Equal("xx-key", http.Requests[0].Headers["x-api-key"]);
        Assert.Equal("-22.0;14.0", http.Requests[0].Headers["geolocation"]);
    }

    [Fact]
    public async Task MovieGlu_needs_credentials_for_the_country_and_returns_only_https_booking_links()
    {
        var http = new ScriptedHandler();
        var client = MovieGlu(http, sandbox: false);
        Assert.True(client.IsConfiguredFor("US"));
        Assert.False(client.IsConfiguredFor("IN"));

        var query = new BookingLinkQuery("US", "42", "10636", new DateOnly(2026, 11, 23), "18:20", 32.78, -96.8);
        http.Respond("purchaseConfirmation", """{"url":"https://tickets.example/buy?s=1"}""");
        Assert.Equal("https://tickets.example/buy?s=1", await client.GetBookingUrlAsync(query, default));
        Assert.Contains("cinema_id=10636&film_id=42&date=2026-11-23&time=18%3A20", http.Requests[0].PathAndQuery);

        // MovieGlu's US relay links are http and redirect to https: upgraded, same host and path.
        http.Respond("purchaseConfirmation", """{"url":"http://relay.mvtx.us/?house_id=48354&movie_id=382489&perfd=1"}""");
        Assert.Equal("https://relay.mvtx.us/?house_id=48354&movie_id=382489&perfd=1", await client.GetBookingUrlAsync(query, default));
        http.Respond("purchaseConfirmation", """{"url":"/relative/path"}""");
        Assert.Null(await client.GetBookingUrlAsync(query, default));
        http.Respond("purchaseConfirmation", """{"url":"javascript:alert(1)"}""");
        Assert.Null(await client.GetBookingUrlAsync(query, default));
    }

    [Fact]
    public void Titles_match_only_when_unique_and_never_against_a_different_imdb_id()
    {
        List<MovieGluClient.Film> films = [new(1, "tt1", "Jailer 2"), new(2, null, "Kantara"), new(3, null, "Devara"), new(4, null, "Devara")];

        Assert.Equal(1, MovieGluClient.Match(films, "tt1", "Anything")?.FilmId);
        Assert.Null(MovieGluClient.Match(films, "tt9", "Jailer 2")); // same title, different id: not the same movie
        Assert.Equal(2, MovieGluClient.Match(films, null, "KANTARA")?.FilmId);
        Assert.Equal(2, MovieGluClient.Match(films, "tt5", "Kantara")?.FilmId); // the provider has no id to compare
        Assert.Null(MovieGluClient.Match(films, null, "Devara")); // two candidates: no guess
    }

    [Fact]
    public async Task Showtimes_list_cinemas_nearest_first_without_screenings_that_already_started()
    {
        var provider = new FakeShowtimes
        {
            Result = new ShowtimeResult("MovieGlu", "Showtimes from MovieGlu", false, "42",
            [
                new("far", "Far Cinema", "Road 1", "Hyderabad", 17.50, 78.40, [new("Standard", [new("19:00", "21:30")])]),
                new("near", "Near Cinema", null, null, 17.41, 78.45, [new("Standard", [new("17:30", null), new("18:30", "21:00")]), new("IMAX", [new("12:00", null)])]),
                new("done", "Done Cinema", null, null, 17.41, 78.45, [new("Standard", [new("10:00", null)])]),
            ], Evening),
        };
        var client = Client(provider, supported: true);
        var movie = await FirstMovieAsync(client);

        var body = await Showtimes(client, new { itemId = movie, country = "IN", latitude = 17.4123, longitude = 78.4489, date = "2026-11-23", timeZone = "Asia/Kolkata" });

        Assert.True(body.GetProperty("supported").GetBoolean());
        Assert.Equal("near you", body.GetProperty("near").GetString());
        Assert.Equal(17.412, body.GetProperty("searchLatitude").GetDouble());
        var cinemas = body.GetProperty("cinemas").EnumerateArray().ToList();
        Assert.Equal(["Near Cinema", "Far Cinema"], cinemas.Select(c => c.GetProperty("name").GetString()));
        var near = cinemas[0].GetProperty("formats").EnumerateArray().ToList();
        Assert.Equal("Standard", Assert.Single(near).GetProperty("name").GetString());
        Assert.Equal(["18:30"], near[0].GetProperty("times").EnumerateArray().Select(t => t.GetProperty("start").GetString()));
        Assert.Equal("Road 1, Hyderabad", cinemas[1].GetProperty("address").GetString());
        Assert.True(cinemas[0].GetProperty("distanceMeters").GetInt32() < cinemas[1].GetProperty("distanceMeters").GetInt32());

        var query = Assert.Single(provider.Queries);
        Assert.Equal(("IN", new DateOnly(2026, 11, 23), 17.412, 78.449), (query.Country, query.Date, query.Latitude, query.Longitude));
    }

    [Fact]
    public async Task Showtimes_say_so_when_unsupported_not_listed_or_out_of_range()
    {
        var unsupported = Client(new FakeShowtimes(), supported: false);
        var movie = await FirstMovieAsync(unsupported);
        var none = await Showtimes(unsupported, new { itemId = movie, country = "US", latitude = 32.78, longitude = -96.8 });
        Assert.False(none.GetProperty("supported").GetBoolean());
        Assert.Empty(none.GetProperty("cinemas").EnumerateArray());

        var notListed = Client(new FakeShowtimes { Result = new ShowtimeResult("MovieGlu", null, false, null, [], Evening) }, supported: true);
        var empty = await Showtimes(notListed, new { itemId = movie, country = "IN", latitude = 17.41, longitude = 78.45, timeZone = "Asia/Kolkata" });
        Assert.Contains("doesn't list", empty.GetProperty("note").GetString());

        var later = await Showtimes(notListed, new { itemId = movie, country = "IN", latitude = 17.41, longitude = 78.45, date = "2026-12-20", timeZone = "Asia/Kolkata" });
        Assert.Contains("next 13 days", later.GetProperty("note").GetString());

        var noPlace = await Showtimes(notListed, new { itemId = movie, country = "IN" });
        Assert.Contains("Share your location", noPlace.GetProperty("note").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await notListed.PostAsJsonAsync("/api/discovery/showtimes", new { country = "IN" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await notListed.PostAsJsonAsync("/api/discovery/showtimes", new { itemId = movie, country = "IN", date = "23/11/2026" })).StatusCode);
    }

    [Fact]
    public async Task Booking_links_come_from_the_provider_or_say_why_not()
    {
        var provider = new FakeShowtimes { Link = new BookingLinkResult("https://tickets.example/s/1", "MovieGlu", Evening) };
        var client = Client(provider, supported: true);
        object Body(string start = "18:30") => new { country = "IN", filmId = "42", cinemaId = "near", date = "2026-11-23", start, latitude = 17.41, longitude = 78.45 };

        var response = await client.PostAsJsonAsync("/api/discovery/showtimes/booking-link", Body());
        var link = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("https://tickets.example/s/1", link.GetProperty("url").GetString());
        Assert.Equal("18:30", Assert.Single(provider.Bookings).Start);

        provider.Link = new BookingLinkResult(null, "MovieGlu", Evening);
        var none = await (await client.PostAsJsonAsync("/api/discovery/showtimes/booking-link", Body())).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, none.GetProperty("url").ValueKind);
        Assert.Contains("no online booking", none.GetProperty("note").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/discovery/showtimes/booking-link", Body("6pm"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/discovery/showtimes/booking-link",
            new { country = "IN", filmId = "../x", cinemaId = "1", date = "2026-11-23", start = "18:30", latitude = 1.0, longitude = 1.0 })).StatusCode);
    }

    [Fact]
    public async Task Now_showing_shares_the_film_list_with_showtimes_so_it_costs_one_request_per_area_and_hour()
    {
        var http = new ScriptedHandler();
        http.Respond("filmsNowShowing", """{"films":[{"film_id":409965,"imdb_title_id":"tt33044571","film_name":"Aakasamlo Oka Tara"},{"film_id":5,"imdb_title_id":"","film_name":"No Id"}]}""");
        http.Respond("filmShowTimes", """{"cinemas":[]}""");
        var client = MovieGlu(http, sandbox: false);

        var showing = await client.NowShowingAsync("US", 33.046, -96.994, default);
        Assert.Equal([("409965", "tt33044571"), ("5", (string?)null)], showing.Films.Select(f => (f.FilmId, f.ImdbId)));

        await client.SearchAsync(new ShowtimeQuery("US", "tt33044571", "Aakasamlo Oka Tara", new DateOnly(2026, 11, 23), 33.01, -97.01, 10), default);
        Assert.Single(http.Requests, r => r.PathAndQuery.Contains("filmsNowShowing"));
    }

    [Fact]
    public async Task Now_showing_lists_catalog_titles_in_the_providers_order_importing_a_few_missing_ones_by_imdb_id()
    {
        var known = new Dictionary<string, Guid> { ["tt1"] = Guid.NewGuid(), ["tt2"] = Guid.NewGuid() };
        var importable = new Dictionary<string, Guid> { ["tt3"] = Guid.NewGuid(), ["tt4"] = Guid.NewGuid(), ["tt5"] = Guid.NewGuid(), ["tt6"] = Guid.NewGuid() };
        var catalog = new FakeCatalog(known);
        foreach (var (imdb, title) in new[] { ("tt1", "Known"), ("tt2", "Known too") })
        {
            catalog.Titles[known[imdb]] = title;
        }

        foreach (var (imdb, title) in new[] { ("tt3", "Imported first"), ("tt4", "Imported"), ("tt5", "Imported last"), ("tt6", "Over the cap") })
        {
            catalog.Titles[importable[imdb]] = title;
        }
        var importer = new FakeImporter(importable, catalog);
        var provider = new FakeShowtimes
        {
            Showing = new NowShowingResult("MovieGlu", "Showtimes from MovieGlu", false,
            [
                new("a", "tt3", "Imported first"), new("b", "tt1", "Known"), new("c", null, "No id"), new("d", "tt4", "Imported"),
                new("e", "tt5", "Imported last"), new("f", "tt6", "Over the cap"), new("g", "tt2", "Known too"), new("h", "tt9", "Unknown to TMDB"),
            ], Evening),
        };
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddScoped<IShowtimeProvider>(_ => provider);
            s.AddScoped<ILiveDataCoverage>(_ => new FixedCoverage(true));
            s.AddScoped<Scoutzo.Modules.Catalog.Contracts.ICatalogQueries>(_ => catalog);
            s.AddScoped<ITitleImporter>(_ => importer);
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");

        var body = await (await client.PostAsJsonAsync("/api/discovery/now-showing", new { country = "US", latitude = 33.046, longitude = -96.994 }))
            .Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(body.GetProperty("supported").GetBoolean());
        Assert.Equal(["Imported first", "Known", "Imported", "Imported last", "Known too"],
            body.GetProperty("titles").EnumerateArray().Select(t => t.GetProperty("title").GetString()));
        Assert.Equal(["tt3", "tt4", "tt5"], importer.Asked); // three imports at most; tt6 and tt9 wait for the next request

        var unsupported = Client(new FakeShowtimes(), supported: false);
        var none = await (await unsupported.PostAsJsonAsync("/api/discovery/now-showing", new { country = "US", city = "Lewisville" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(none.GetProperty("supported").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, (await unsupported.PostAsJsonAsync("/api/discovery/now-showing", new { country = "US", latitude = 1.0 })).StatusCode);
    }

    private static MovieGluClient MovieGlu(ScriptedHandler handler, bool sandbox)
    {
        var options = new MovieGluOptions
        {
            Client = "SCOU",
            Sandbox = sandbox,
            Territories =
            {
                ["US"] = new() { ApiKey = "us-key", Authorization = "Basic us" },
                ["XX"] = new() { ApiKey = "xx-key", Authorization = "Basic xx" },
            },
        };
        var http = new HttpClient(handler) { BaseAddress = options.BaseUrl };
        return new MovieGluClient(http, Options.Create(options), new MemoryCache(new MemoryCacheOptions()), new MovableTime(Evening));
    }

    private HttpClient Client(FakeShowtimes provider, bool supported)
    {
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddScoped<IShowtimeProvider>(_ => provider);
            s.AddScoped<ILiveDataCoverage>(_ => new FixedCoverage(supported));
            s.AddScoped<IPlacesProvider>(_ => new HomePlacesTests.FakePlaces());
            s.AddSingleton<TimeProvider>(new MovableTime(Evening));
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static async Task<string> FirstMovieAsync(HttpClient client)
    {
        var page = await client.GetFromJsonAsync<JsonElement>("/api/catalog/items?kind=movie&pageSize=1");
        return page.GetProperty("items")[0].GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement> Showtimes(HttpClient client, object body)
    {
        var response = await client.PostAsJsonAsync("/api/discovery/showtimes", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private sealed class FakeShowtimes : IShowtimeProvider
    {
        public ShowtimeResult? Result { get; init; }

        public BookingLinkResult? Link { get; set; }

        public NowShowingResult? Showing { get; init; }

        public List<ShowtimeQuery> Queries { get; } = [];

        public List<BookingLinkQuery> Bookings { get; } = [];

        public Task<ShowtimeResult?> SearchAsync(ShowtimeQuery query, CancellationToken cancellationToken)
        {
            Queries.Add(query);
            return Task.FromResult(Result);
        }

        public Task<NowShowingResult?> NowShowingAsync(string country, double latitude, double longitude, CancellationToken cancellationToken) =>
            Task.FromResult(Showing);

        public Task<BookingLinkResult?> GetBookingLinkAsync(BookingLinkQuery query, CancellationToken cancellationToken)
        {
            Bookings.Add(query);
            return Task.FromResult(Link);
        }
    }

    private sealed class FakeCatalog(Dictionary<string, Guid> imdb) : Scoutzo.Modules.Catalog.Contracts.ICatalogQueries
    {
        public Dictionary<string, Guid> Imdb { get; } = imdb;

        public Dictionary<Guid, string> Titles { get; } = [];

        public Task<Guid?> FindIdByExternalIdAsync(string source, string value, CancellationToken cancellationToken) =>
            Task.FromResult(source == "imdb" && Imdb.TryGetValue(value, out var id) ? id : (Guid?)null);

        public Task<string?> GetExternalIdAsync(Guid itemId, string source, CancellationToken cancellationToken) =>
            Task.FromResult<string?>(Imdb.FirstOrDefault(p => p.Value == itemId).Key);

        public Task<IReadOnlyList<Scoutzo.Modules.Catalog.Contracts.CatalogItemSummary>> GetSummariesAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Scoutzo.Modules.Catalog.Contracts.CatalogItemSummary>>(
            [.. ids.Select(id => new Scoutzo.Modules.Catalog.Contracts.CatalogItemSummary(id, "movie",
                Titles.GetValueOrDefault(id, "?"), "?", "en", 2026, null, 7, []))]);

        public Task<IReadOnlyList<Scoutzo.Modules.Catalog.Contracts.CatalogItemSummary>> GetPopularAsync(
            Scoutzo.Modules.Catalog.Contracts.PopularTitlesQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Scoutzo.Modules.Catalog.Contracts.CatalogItemSummary>>([]);
    }

    private sealed class FakeImporter(Dictionary<string, Guid> importable, FakeCatalog catalog) : ITitleImporter
    {
        public List<string> Asked { get; } = [];

        public Task<Guid?> ImportMovieByImdbAsync(string imdbId, CancellationToken cancellationToken)
        {
            Asked.Add(imdbId);
            if (!importable.TryGetValue(imdbId, out var id))
            {
                return Task.FromResult<Guid?>(null);
            }

            catalog.Imdb[imdbId] = id;
            return Task.FromResult<Guid?>(id);
        }
    }

    private sealed class FixedCoverage(bool supported) : ILiveDataCoverage
    {
        public Task<LiveDataCoverage> GetCoverageAsync(string country, CancellationToken cancellationToken) =>
            Task.FromResult(new LiveDataCoverage(country, [.. Enum.GetValues<LiveDataCapability>().Select(c =>
                supported && c is LiveDataCapability.Showtimes or LiveDataCapability.BookingLinks
                    ? new LiveDataSupport(c, true, "MovieGlu", null)
                    : new LiveDataSupport(c, false, null, null))]));
    }

    /// <summary>Answers by the first path segment; records each request's path and headers.</summary>
    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, (string? Body, HttpStatusCode Status)> responses = [];

        public List<(string PathAndQuery, Dictionary<string, string> Headers)> Requests { get; } = [];

        public void Respond(string method, string? body, HttpStatusCode status = HttpStatusCode.OK) => responses[method] = (body, status);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            Requests.Add((uri.PathAndQuery, request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase)));
            var (body, status) = responses[uri.AbsolutePath.Trim('/')];
            return Task.FromResult(new HttpResponseMessage(status)
            {
                Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
