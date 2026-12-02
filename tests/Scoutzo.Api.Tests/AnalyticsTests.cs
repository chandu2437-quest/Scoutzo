using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Scoutzo.Api.Tests;

/// <summary>Anonymous usage events: a fixed vocabulary, counted in memory, never anything personal.</summary>
public class AnalyticsTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    private const string AdminKey = "analytics-test-key";

    /// <summary>Its own app (and so its own counts), with an admin key and the flag as asked.</summary>
    private HttpClient Client(bool on = true)
    {
        var client = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Admin:ApiKey"] = AdminKey,
            ["FeatureManagement:Analytics.Events"] = on ? "true" : "false",
        }))).CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        client.DefaultRequestHeaders.Add("X-Admin-Key", AdminKey);
        return client;
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, object body) => client.PostAsJsonAsync("/api/analytics/events", body);

    private static async Task<JsonElement> Summary(HttpClient client) =>
        await (await client.GetAsync("/api/admin/analytics/summary")).Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Events_are_counted_per_kind_and_listed_most_frequent_first()
    {
        var client = Client();
        var hotel = new { name = "outbound_click", surface = "trips", target = "hotel", provider = "booking-com", country = "us" };

        Assert.Equal(HttpStatusCode.Accepted, (await Send(client, hotel)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Send(client, hotel)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await Send(client, new { name = "plan_saved", surface = "builder" })).StatusCode);

        var summary = await Summary(client);
        Assert.Equal(3, summary.GetProperty("total").GetInt64());
        var events = summary.GetProperty("events").EnumerateArray().ToList();
        Assert.Equal(2, events.Count);
        Assert.Equal(("outbound_click", "trips", "hotel", "booking-com", "US", 2L),
            (events[0].GetProperty("name").GetString(), events[0].GetProperty("surface").GetString(), events[0].GetProperty("target").GetString(),
                events[0].GetProperty("provider").GetString(), events[0].GetProperty("country").GetString(), events[0].GetProperty("count").GetInt64()));
        Assert.Equal("plan_saved", events[1].GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, events[1].GetProperty("target").ValueKind);
    }

    [Theory]
    [InlineData("""{"name":"page_view","surface":"home"}""", "name")]
    [InlineData("""{"surface":"home"}""", "name")]
    [InlineData("""{"name":"plan_saved","surface":"checkout"}""", "surface")]
    [InlineData("""{"name":"outbound_click","surface":"title"}""", "target")]
    [InlineData("""{"name":"outbound_click","surface":"title","target":"https://example.com/?q=me"}""", "target")]
    [InlineData("""{"name":"plan_saved","surface":"builder","target":"maps"}""", "target")]
    [InlineData("""{"name":"outbound_click","surface":"title","target":"streaming","provider":"Someone's Name <a@b.c>"}""", "provider")]
    [InlineData("""{"name":"plan_saved","surface":"builder","provider":"netflix"}""", "provider")]
    [InlineData("""{"name":"plan_saved","surface":"builder","country":"FR"}""", "country")]
    public async Task Anything_outside_the_fixed_vocabulary_is_rejected_and_not_counted(string json, string field)
    {
        var client = Client();

        var response = await client.PostAsync("/api/analytics/events", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), problem.ToString());
        Assert.Equal(0, (await Summary(client)).GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task With_the_flag_off_events_are_accepted_and_ignored()
    {
        var client = Client(on: false);

        Assert.Equal(HttpStatusCode.Accepted, (await Send(client, new { name = "plan_saved", surface = "builder" })).StatusCode);

        Assert.Equal(0, (await Summary(client)).GetProperty("total").GetInt64());
    }

    [Fact]
    public async Task The_summary_needs_the_admin_key_and_recording_needs_the_csrf_header()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/admin/analytics/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(factory.CreateClient(), new { name = "plan_saved", surface = "builder" })).StatusCode);
    }
}
