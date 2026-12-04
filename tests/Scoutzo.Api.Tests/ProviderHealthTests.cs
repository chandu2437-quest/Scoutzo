using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.BuildingBlocks.Http;
using Scoutzo.Modules.Ingestion.ExternalServices.GooglePlaces;

namespace Scoutzo.Api.Tests;

public class ProviderHealthTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public async Task Health_needs_the_admin_key()
    {
        var response = await factory.CreateClient().GetAsync("/api/admin/providers/health");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Every_provider_is_listed_and_one_without_a_key_says_so()
    {
        var body = await Health(factory.CreateClient());

        var providers = body.GetProperty("providers").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetString()!);
        Assert.Equal(["airscraper", "google-places", "here", "movieglu", "nager-date", "tmdb", "weatherapi", "zeptomail"], providers.Keys.Order());
        Assert.Equal("notConfigured", providers["google-places"].GetProperty("status").GetString());
        Assert.Equal("Google Places", providers["google-places"].GetProperty("name").GetString());
        Assert.Equal("noCallsYet", providers["nager-date"].GetProperty("status").GetString()); // a public feed, not called yet
        Assert.Equal(0, providers["here"].GetProperty("calls").GetInt64());
        Assert.Equal(JsonValueKind.Null, providers["here"].GetProperty("medianMs").ValueKind);
    }

    [Fact]
    public async Task Calls_are_counted_as_the_provider_answers_or_fails_and_nothing_about_the_request_is_kept()
    {
        var google = new SwitchableHandler();
        var app = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["GooglePlaces:ApiKey"] = "secret-test-key" }));
            b.ConfigureTestServices(s => s.AddHttpClient<GooglePlacesClient>().ConfigurePrimaryHttpMessageHandler(() => google));
        });
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        var search = new { category = "restaurants", country = "IN", latitude = 17.4123, longitude = 78.4488 };

        await client.PostAsJsonAsync("/api/discovery/places/browse", search);
        var healthy = Provider(await Health(client), "google-places");
        Assert.Equal("healthy", healthy.GetProperty("status").GetString());
        Assert.Equal(1, healthy.GetProperty("calls").GetInt64());
        Assert.Equal(0, healthy.GetProperty("failures").GetInt64());
        Assert.Equal(JsonValueKind.Number, healthy.GetProperty("medianMs").ValueKind);
        Assert.Equal(JsonValueKind.String, healthy.GetProperty("lastSuccessAt").ValueKind);

        // The key is rejected: the page says places couldn't be loaded, and health says why.
        google.Status = HttpStatusCode.Forbidden;
        var failed = await (await client.PostAsJsonAsync("/api/discovery/places/browse", search)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("couldn't be loaded", failed.GetProperty("note").GetString());
        var degraded = Provider(await Health(client), "google-places");
        Assert.Equal("degraded", degraded.GetProperty("status").GetString());
        Assert.Equal("unauthorized", degraded.GetProperty("lastFailureKind").GetString());
        Assert.Equal(2, degraded.GetProperty("calls").GetInt64());
        Assert.Equal(1, degraded.GetProperty("failures").GetInt64());

        // Counts and timings only: no key, words searched or position.
        var text = (await Health(client)).GetRawText();
        Assert.DoesNotContain("secret-test-key", text);
        Assert.DoesNotContain("restaurants", text);
        Assert.DoesNotContain("17.4", text);
    }

    [Fact]
    public void Status_follows_the_latest_calls()
    {
        var time = new MovableTime(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        var log = new ProviderHealthLog(time);
        Assert.Equal(ProviderHealthStatus.NotConfigured, log.Report("p", "P", configured: false).Status);
        Assert.Equal(ProviderHealthStatus.NoCallsYet, log.Report("p", "P", configured: true).Status);

        for (var ms = 100; ms <= 2000; ms += 100)
        {
            log.Record("p", TimeSpan.FromMilliseconds(ms), null);
        }

        var healthy = log.Report("p", "P", true);
        Assert.Equal(ProviderHealthStatus.Healthy, healthy.Status);
        Assert.Equal(1100, healthy.MedianMs);
        Assert.Equal(1900, healthy.P95Ms);

        // One failure: degraded until it answers again; three in a row: down.
        time.Now += TimeSpan.FromMinutes(1);
        log.Record("p", TimeSpan.FromSeconds(10), "timeout");
        var degraded = log.Report("p", "P", true);
        Assert.Equal(ProviderHealthStatus.Degraded, degraded.Status);
        Assert.Equal("timeout", degraded.LastFailureKind);
        Assert.Equal(time.GetUtcNow(), degraded.LastFailureAt);
        Assert.Equal(1100, degraded.MedianMs); // failed calls don't count towards timings

        log.Record("p", TimeSpan.FromSeconds(10), "timeout");
        log.Record("p", TimeSpan.FromSeconds(10), "serverError");
        Assert.Equal(ProviderHealthStatus.Down, log.Report("p", "P", true).Status);

        // It answers again: no longer down, but 3 of the latest 24 failed, so still healthy only once that share drops below a fifth.
        log.Record("p", TimeSpan.FromMilliseconds(200), null);
        Assert.Equal(ProviderHealthStatus.Healthy, log.Report("p", "P", true).Status);
        for (var i = 0; i < 4; i++)
        {
            log.Record("p", TimeSpan.FromSeconds(1), "rateLimited");
            log.Record("p", TimeSpan.FromMilliseconds(200), null);
        }

        var flaky = log.Report("p", "P", true);
        Assert.Equal(ProviderHealthStatus.Degraded, flaky.Status); // 7 of 32
        Assert.Equal(32, flaky.Calls);
        Assert.Equal(7, flaky.Failures);

        // Only the latest calls count towards the status.
        for (var i = 0; i < ProviderHealthLog.Window; i++)
        {
            log.Record("p", TimeSpan.FromMilliseconds(50), null);
        }

        var recovered = log.Report("p", "P", true);
        Assert.Equal(ProviderHealthStatus.Healthy, recovered.Status);
        Assert.Equal(0, recovered.RecentFailures);
        Assert.Equal(7, recovered.Failures);
    }

    private static async Task<JsonElement> Health(HttpClient client)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/providers/health");
        request.Headers.Add("X-Admin-Key", ScoutzoApiFactory.AdminKey);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static JsonElement Provider(JsonElement health, string id) =>
        health.GetProperty("providers").EnumerateArray().Single(p => p.GetProperty("id").GetString() == id);

    private sealed class SwitchableHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent("""{ "places": [] }""", System.Text.Encoding.UTF8, "application/json") });
    }
}
