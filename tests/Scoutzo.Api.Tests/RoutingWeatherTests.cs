using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Scoutzo.Modules.Discovery.Managers;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.Here;
using Scoutzo.Modules.Ingestion.ExternalServices.WeatherApi;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Scoutzo.Api.Tests;

/// <summary>Routing &amp; weather (spec v1): HERE and WeatherAPI adapters, the opening-hours clock, travel fallback, home weather.</summary>
public class RoutingWeatherTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    // Monday 2026-11-23 18:30 UTC (12:30 in Dallas).
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 18, 30, 0, TimeSpan.Zero);

    private const string ForecastJson = """
        {"location":{"tz_id":"America/Chicago"},
         "current":{"air_quality":{"us-epa-index":1}},
         "forecast":{"forecastday":[{"date":"2026-11-23",
            "day":{"maxtemp_c":12.6,"mintemp_c":6.6,"daily_chance_of_rain":3,"condition":{"text":"Sunny "}},
            "astro":{"sunrise":"07:05 AM","sunset":"05:22 PM"},
            "hour":[{"time_epoch":1795456800,"time":"2026-11-23 12:00","temp_c":11.4,"chance_of_rain":0,"wind_kph":14.4,"condition":{"text":"Sunny"},"is_day":1},
                    {"time_epoch":1795460400,"time":"2026-11-23 13:00","temp_c":12.0,"chance_of_rain":70,"wind_kph":10,"condition":{"text":"Light rain"},"is_day":1}]}]},
         "alerts":{"alert":[
            {"headline":"Freeze Warning issued November 23 until November 25 at 9:00AM CST by NWS Fort Worth TX","event":"Freeze Warning","severity":"Severe","urgency":"Expected","expires":"2026-11-24T05:30:00+00:00","instruction":"Take steps now to protect tender plants.","desc":"* WHAT...Sub-freezing temperatures as low as 26."},
            {"headline":"Freeze Warning issued November 23 until November 25 at 9:00AM CST by NWS Fort Worth TX","event":"Freeze Warning","severity":"Severe","expires":"2026-11-24T05:30:00+00:00"},
            {"headline":"Old Flood Watch","event":"Flood Watch","expires":"2026-11-20T00:00:00+00:00"}]}}
        """;

    [Fact]
    public async Task WeatherApi_forecasts_keep_local_times_and_merge_repeated_or_expired_warnings()
    {
        var http = new Scripted(_ => (HttpStatusCode.OK, ForecastJson));
        var client = new WeatherApiClient(new HttpClient(http), Options.Create(new WeatherApiOptions { ApiKey = "wk" }),
            new MemoryCache(new MemoryCacheOptions()), new MovableTime(Now));

        var forecast = await client.ForecastAsync(33.0462, -96.9942, 9, default);

        Assert.Contains("q=33,-97&days=7", http.Requests[0]);
        Assert.Contains("key=wk", http.Requests[0]);
        Assert.Equal("America/Chicago", forecast.TimeZone);
        Assert.Equal(new WeatherDay("2026-11-23", "07:05", "17:22", 12.6, 6.6, 3, "Sunny"), forecast.Days[0]);
        Assert.Equal(("2026-11-23T13:00", 70, "Light rain"), (forecast.Hours[1].LocalTime, forecast.Hours[1].ChanceOfRain, forecast.Hours[1].Condition));
        var alert = Assert.Single(forecast.Alerts); // the repeat is merged, the expired Flood Watch dropped
        Assert.Equal(("Freeze Warning", "Severe", "Expected"), (alert.Event, alert.Severity, alert.Urgency));
        Assert.Equal("Take steps now to protect tender plants.", alert.Instruction);
        Assert.Equal(1, forecast.AirQualityIndex);

        await client.ForecastAsync(33.04, -96.98, 7, default);
        Assert.Single(http.Requests); // same ~10 km cell and horizon: cached
    }

    [Fact]
    public void Weather_advice_follows_fixed_thresholds_with_warnings_first()
    {
        WeatherHour Hour(double temp = 20, int rain = 0, double wind = 5) => new(Now, "2026-11-23T18:00", temp, rain, wind, "", true);
        var warning = new Scoutzo.Modules.Discovery.BusinessObjects.WeatherWarning("Flood Watch", "Flood Watch until 9 PM", "Moderate", null, null, null, null);

        Assert.StartsWith("Official weather warning", WeatherNowManager.Advice([warning], 90, "18:00", [Hour(rain: 90)], 5));
        Assert.Equal("Rain likely from 6 PM: indoor ideas first.", WeatherNowManager.Advice([], 60, "18:00", [Hour(rain: 60)], 1));
        Assert.Null(WeatherNowManager.Advice([], 40, null, [Hour(rain: 40)], 1));
        Assert.StartsWith("Very hot", WeatherNowManager.Advice([], 10, null, [Hour(temp: 38)], 1));
        Assert.StartsWith("Windy", WeatherNowManager.Advice([], 10, null, [Hour(wind: 45)], 1));
        Assert.StartsWith("Poor air quality", WeatherNowManager.Advice([], 10, null, [Hour()], 4));
    }

    [Fact]
    public async Task Home_weather_for_a_city_shows_now_today_and_warnings_as_issued()
    {
        var weather = new FakeWeather(WeatherApiClient.Map(
            JsonSerializer.Deserialize<WeatherApiClient.WaForecast>(ForecastJson, new JsonSerializerOptions(JsonSerializerDefaults.Web))!,
            "WeatherAPI.com", "Weather from WeatherAPI.com", Now));
        var client = Client(weather);

        var body = await Post(client, "/api/discovery/weather", new { country = "US", region = "TX", city = "Lewisville" });

        Assert.Equal(("in Lewisville", 11.4, "Sunny"), (body.GetProperty("near").GetString(), body.GetProperty("temperatureC").GetDouble(), body.GetProperty("condition").GetString()));
        Assert.Equal((70, "13:00", "17:22"), (body.GetProperty("chanceOfRainNext6Hours").GetInt32(), body.GetProperty("rainFrom").GetString(), body.GetProperty("sunset").GetString()));
        var warning = Assert.Single(body.GetProperty("warnings").EnumerateArray());
        Assert.Equal("Freeze Warning", warning.GetProperty("event").GetString());
        Assert.StartsWith("Official weather warning", body.GetProperty("advice").GetString());
        Assert.Equal((33.046, -96.994), (weather.Asked!.Value.Lat, weather.Asked.Value.Lng));

        var noCity = await Post(client, "/api/discovery/weather", new { country = "US" });
        Assert.Contains("Choose a city", noCity.GetProperty("note").GetString());
        var unsupported = await Post(Client(new FakeWeather(null)), "/api/discovery/weather", new { country = "US", city = "Lewisville" });
        Assert.False(unsupported.GetProperty("supported").GetBoolean());
    }

    [Fact]
    public async Task Here_routes_by_mode_and_departure_and_caches_per_bucket()
    {
        var http = new Scripted(url => url.Contains("revgeocode")
            ? (HttpStatusCode.OK, """{"items":[{"timeZone":{"name":"America/Chicago"}}]}""")
            : (HttpStatusCode.OK, """{"routes":[{"sections":[{"summary":{"length":12200,"duration":840,"typicalDuration":845}}]}]}"""));
        var client = new HereClient(new HttpClient(http), Options.Create(new HereOptions { ApiKey = "hk" }),
            new MemoryCache(new MemoryCacheOptions()), new MovableTime(Now));
        var departure = new DateTimeOffset(2026, 11, 24, 0, 5, 0, TimeSpan.Zero);

        var route = await client.RouteAsync(new RouteQuery("US", 33.0462, -96.9942, 32.9688, -97.041, TravelMode.Scooter, departure), default);

        Assert.Equal(new RouteEstimate(12200, 840, 845, true, "HERE", Now), route);
        Assert.Contains("transportMode=scooter&origin=33.046,-96.994&destination=32.969,-97.041", http.Requests[0]);
        Assert.Contains("departureTime=2026-11-24T00%3A00%3A00Z", http.Requests[0]); // 15-minute bucket
        Assert.Contains("apikey=hk", http.Requests[0]);

        await client.RouteAsync(new RouteQuery("US", 33.0463, -96.9941, 32.9688, -97.041, TravelMode.Scooter, departure.AddMinutes(5)), default);
        Assert.Single(http.Requests);

        Assert.Equal("America/Chicago", await client.TimeZoneAtAsync(31.76, -106.49, default));
        Assert.Contains("revgeocode?at=31.8,-106.5&show=tz", http.Requests[1]);
    }

    [Fact]
    public void Opening_hours_cover_whole_slots_past_midnight_and_across_the_week()
    {
        // Mon–Sat 11:00–22:00, Saturday 18:00 – Sunday 02:00, Sunday 23:00 – Monday 01:00.
        OpeningPeriod[] hours =
        [
            new(1, "11:00", 1, "22:00"), new(6, "18:00", 0, "02:00"), new(0, "23:00", 1, "01:00"),
        ];
        var monday = new DateTime(2026, 11, 23);
        Assert.True(PlanClock.OpenThroughout(hours, monday.AddHours(18), monday.AddHours(19.25)));
        Assert.False(PlanClock.OpenThroughout(hours, monday.AddHours(21.5), monday.AddHours(22.5))); // runs past closing
        var saturday = new DateTime(2026, 11, 28);
        Assert.True(PlanClock.OpenThroughout(hours, saturday.AddHours(23.5), saturday.AddHours(25.5))); // past midnight
        var sunday = new DateTime(2026, 11, 29);
        Assert.True(PlanClock.OpenThroughout(hours, sunday.AddHours(23.5), sunday.AddHours(24.5))); // across the week's end
        Assert.Null(PlanClock.OpenThroughout(null, monday, monday.AddHours(1))); // unknown, never assumed open
        Assert.True(PlanClock.OpenThroughout([new(0, "00:00", null, null)], monday, monday.AddHours(3))); // 24/7
        Assert.Equal("Monday: 11 AM – 10 PM", PlanClock.HoursOn(["Monday: 11 AM – 10 PM", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"], monday));
    }

    [Fact]
    public async Task Travel_uses_the_routing_provider_and_falls_back_to_a_labelled_estimate()
    {
        var routed = new TravelTimes(new FakeRouting(new RouteEstimate(12200, 840, null, true, "HERE", Now)), NullLogger<TravelTimes>.Instance);
        var leg = await routed.LegAsync("US", "dinner", "movie", (33.0462, -96.9942), (32.9688, -97.041), TravelMode.Car, Now, 15, default);
        Assert.Equal(("HERE", 14, TravelMode.Car, true, 15), (leg.Source, leg.Minutes, leg.Mode, leg.TrafficAware, leg.BufferMinutes));

        var failing = new TravelTimes(new FakeRouting(null, fail: true), NullLogger<TravelTimes>.Instance);
        var estimate = await failing.LegAsync("US", "dessert", "walk", (33.0462, -96.9942), (33.0500, -96.9942), TravelMode.Car, Now, 5, default);
        Assert.Equal((TravelTimes.Estimate, TravelMode.Walk, false), (estimate.Source, estimate.Mode, estimate.TrafficAware)); // 420 m: walked
        Assert.InRange(estimate.Minutes, 6, 9);
    }

    private HttpClient Client(IWeatherProvider weather)
    {
        var app = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddScoped<IWeatherProvider>(_ => weather);
            s.AddScoped<IPlacesProvider>(_ => new HomePlacesTests.FakePlaces());
            s.AddScoped<IRoutingProvider>(_ => new FakeRouting(null));
            s.AddSingleton<TimeProvider>(new MovableTime(Now));
        }));
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        return client;
    }

    private static async Task<JsonElement> Post(HttpClient client, string path, object body)
    {
        var response = await client.PostAsJsonAsync(path, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    internal sealed class FakeWeather(WeatherForecast? forecast) : IWeatherProvider
    {
        public (double Lat, double Lng)? Asked { get; private set; }

        public Task<WeatherForecast?> ForecastAsync(string country, double latitude, double longitude, int days, CancellationToken cancellationToken)
        {
            Asked = (latitude, longitude);
            return Task.FromResult(forecast);
        }
    }

    internal sealed class FakeRouting(RouteEstimate? route, bool fail = false, string? zone = null) : IRoutingProvider
    {
        public Task<RouteEstimate?> RouteAsync(RouteQuery query, CancellationToken cancellationToken) =>
            fail ? throw new HttpRequestException("down") : Task.FromResult(route);

        public Task<string?> TimeZoneAtAsync(string country, double latitude, double longitude, CancellationToken cancellationToken) =>
            Task.FromResult(zone);
    }

    private sealed class Scripted(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            Requests.Add(url);
            var (status, body) = answer(url);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
