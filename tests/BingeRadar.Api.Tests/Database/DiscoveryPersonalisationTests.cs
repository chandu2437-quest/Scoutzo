using System.Net.Http.Json;
using System.Text.Json;

namespace BingeRadar.Api.Tests.Database;

/// <summary>Signed in, saved ideas nudge similar ones up, and the saved idea itself is marked.</summary>
[Collection(SqlServerCollection.Name)]
public class DiscoveryPersonalisationTests(SqlServerFixture db)
{
    [Fact]
    public async Task Saved_ideas_personalise_recommendations()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var watchlist = (await (await client.GetAsync("/api/collections")).Json()).EnumerateArray()
            .Single(c => c.GetProperty("isDefault").GetBoolean()).GetProperty("id").GetGuid();
        var games = await (await client.GetAsync("/api/experiences?q=board%20game")).Json();
        var boardGameId = games.GetProperty("items")[0].GetProperty("id").GetGuid();
        (await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "experience", itemId = boardGameId })).EnsureSuccessStatusCode();

        var body = await (await client.PostAsJsonAsync("/api/discovery/recommend",
            new { occasion = "stay-in", country = "US", timeZone = "America/New_York", limit = 50 })).Json();

        var results = body.GetProperty("results").EnumerateArray().ToList();
        var saved = results.Single(r => r.GetProperty("experience").GetProperty("id").GetGuid() == boardGameId);
        Assert.True(saved.GetProperty("isSaved").GetBoolean());
        Assert.Contains("In your saved ideas", Reasons(saved));
        var videoGames = results.Single(r => r.GetProperty("experience").GetProperty("slug").GetString() == "video-game-night");
        Assert.Contains("Similar to ideas you've saved", Reasons(videoGames));

        // Signed out, the same request has no personal reasons.
        var anonymous = ApiClient.Create(db.Factory);
        var plain = await (await anonymous.PostAsJsonAsync("/api/discovery/recommend",
            new { occasion = "stay-in", country = "US", timeZone = "America/New_York", limit = 50 })).Json();
        Assert.DoesNotContain(plain.GetProperty("results").EnumerateArray(), r => Reasons(r).Any(x => x.Contains("saved")));
    }

    private static List<string> Reasons(JsonElement result) =>
        [.. result.GetProperty("matchReasons").EnumerateArray().Select(m => m.GetString()!)];
}
