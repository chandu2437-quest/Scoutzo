using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BingeRadar.Api.Tests;

/// <summary>POST /api/discovery/recommend against the seeded ideas, signed out.</summary>
public class DiscoveryEndpointsTests : IClassFixture<BingeRadarApiFactory>
{
    private readonly HttpClient _client;

    public DiscoveryEndpointsTests(BingeRadarApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Quest-Csrf", "1");
    }

    private async Task<JsonElement> Recommend(object body)
    {
        var response = await _client.PostAsJsonAsync("/api/discovery/recommend", body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static List<JsonElement> Results(JsonElement body) => [.. body.GetProperty("results").EnumerateArray()];

    [Fact]
    public async Task One_tap_gives_ranked_ideas_with_honest_assumptions()
    {
        var body = await Recommend(new { occasion = "tonight", country = "IN" });

        var results = Results(body);
        Assert.InRange(results.Count, 3, 12);
        Assert.All(results, r => Assert.Contains("tonight", r.GetProperty("experience").GetProperty("occasions").EnumerateArray().Select(o => o.GetString())));
        var scores = results.Select(r => r.GetProperty("score").GetInt32()).ToList();
        Assert.Equal(scores.OrderByDescending(s => s), scores);

        var assumptions = body.GetProperty("assumptions").EnumerateArray().Select(a => a.GetString()!).ToList();
        Assert.Contains(assumptions, a => a.Contains("Asia/Kolkata") && a.Contains("didn't share"));
        Assert.Contains(assumptions, a => a.Contains("estimates"));
        Assert.Equal("Asia/Kolkata", body.GetProperty("criteria").GetProperty("timeZone").GetString());
        Assert.False(body.GetProperty("places").GetProperty("available").GetBoolean());
    }

    [Fact]
    public async Task Browser_time_zone_is_used_and_not_listed_as_an_assumption()
    {
        var body = await Recommend(new { occasion = "weekend", country = "US", timeZone = "America/Chicago" });

        Assert.Equal("America/Chicago", body.GetProperty("criteria").GetProperty("timeZone").GetString());
        Assert.True(body.GetProperty("criteria").GetProperty("timeZoneFromBrowser").GetBoolean());
        Assert.DoesNotContain(body.GetProperty("assumptions").EnumerateArray(), a => a.GetString()!.Contains("didn't share"));
    }

    [Fact]
    public async Task Chips_are_must_haves_and_explain_the_match()
    {
        var body = await Recommend(new
        {
            occasion = "tonight", country = "IN", timeZone = "Asia/Kolkata",
            setting = "out", goodFor = "friends", maxCost = "low", maxMinutes = 80, interests = new[] { "snacks" },
        });

        var results = Results(body);
        Assert.NotEmpty(results);
        Assert.True(body.GetProperty("excludedCount").GetInt32() > 0);
        foreach (var r in results)
        {
            var e = r.GetProperty("experience");
            Assert.NotEqual("atHome", e.GetProperty("setting").GetString());
            Assert.Contains("friends", e.GetProperty("goodFor").EnumerateArray().Select(g => g.GetString()));
            Assert.Contains(e.GetProperty("costLevel").GetString(), new[] { "free", "low" });
            Assert.True(e.GetProperty("durationMinutes").GetInt32() <= 80);
        }

        var top = results[0];
        Assert.Equal("street-food-snack-run", top.GetProperty("experience").GetProperty("slug").GetString());
        var reasons = top.GetProperty("matchReasons").EnumerateArray().Select(m => m.GetString()).ToList();
        Assert.Contains("Matches your interests: Snacks & street food", reasons);
        Assert.Contains("Good for friends", reasons);
    }

    [Fact]
    public async Task Surprise_me_mixes_occasions()
    {
        var body = await Recommend(new { occasion = "surprise-me", country = "US", limit = 20 });

        var occasions = Results(body).SelectMany(r => r.GetProperty("experience").GetProperty("occasions").EnumerateArray().Select(o => o.GetString())).ToHashSet();
        Assert.True(occasions.Count >= 4);
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "occasion": "brunch" }""")]
    [InlineData("""{ "occasion": "tonight", "country": "GB" }""")]
    [InlineData("""{ "occasion": "tonight", "timeZone": "Mars/Olympus" }""")]
    [InlineData("""{ "occasion": "tonight", "setting": "space" }""")]
    [InlineData("""{ "occasion": "tonight", "goodFor": "pets" }""")]
    [InlineData("""{ "occasion": "tonight", "maxCost": "cheap" }""")]
    [InlineData("""{ "occasion": "tonight", "maxMinutes": 5 }""")]
    [InlineData("""{ "occasion": "tonight", "interests": ["sleeping"] }""")]
    [InlineData("""{ "occasion": "tonight", "limit": 0 }""")]
    public async Task Invalid_requests_are_400(string json)
    {
        var response = await _client.PostAsync("/api/discovery/recommend", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Needs_the_csrf_header_like_every_post()
    {
        using var bare = new BingeRadarApiFactory().CreateClient();
        Assert.Equal(HttpStatusCode.Forbidden, (await bare.PostAsJsonAsync("/api/discovery/recommend", new { occasion = "tonight" })).StatusCode);
    }
}
