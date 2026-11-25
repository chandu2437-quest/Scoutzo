using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class PreferencesTests(SqlServerFixture db)
{
    [Fact]
    public async Task Options_are_public_and_list_interests_cuisines_and_languages()
    {
        var options = await (await ApiClient.Create(db.Factory).GetAsync("/api/users/preferences/options")).Json();

        Assert.Contains("outdoors", Codes(options.GetProperty("interests")));
        Assert.Contains("south-indian", Codes(options.GetProperty("cuisines")));
        Assert.Equal("South Indian", options.GetProperty("cuisines")[0].GetProperty("name").GetString());
        Assert.Contains("te", options.GetProperty("movieLanguages").EnumerateArray().Select(l => l.GetString()));
        Assert.Equal(10, options.GetProperty("maxInterests").GetInt32());
    }

    [Fact]
    public async Task Preferences_need_sign_in_and_start_empty()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.Create(db.Factory).GetAsync("/api/users/me/preferences")).StatusCode);

        var client = await ApiClient.SignedInAsync(db.Factory);
        var empty = await (await client.GetAsync("/api/users/me/preferences")).Json();

        Assert.Empty(empty.GetProperty("interests").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("updatedAt").ValueKind);
    }

    [Fact]
    public async Task Streaming_services_are_saved_and_kept_by_forms_that_dont_send_them()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        static string[] Services(JsonElement p) => [.. p.GetProperty("streamingServices").EnumerateArray().Select(x => x.GetString()!)];

        var saved = await (await client.PutAsJsonAsync("/api/users/me/preferences", new { streamingServices = new[] { "8", "1796", "8", "337" } })).Json();
        Assert.Equal(["8", "1796", "337"], Services(saved));

        // The onboarding form sends only the other lists: services stay.
        var other = await (await client.PutAsJsonAsync("/api/users/me/preferences", new { movieLanguages = new[] { "te" } })).Json();
        Assert.Equal(["8", "1796", "337"], Services(other));
        Assert.Equal(["8", "1796", "337"], Services(await (await client.GetAsync("/api/users/me/preferences")).Json()));

        var cleared = await (await client.PutAsJsonAsync("/api/users/me/preferences", new { streamingServices = Array.Empty<string>() })).Json();
        Assert.Empty(Services(cleared));

        var bad = await client.PutAsJsonAsync("/api/users/me/preferences", new { streamingServices = new[] { "netflix" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Equal(30, (await (await ApiClient.Create(db.Factory).GetAsync("/api/users/preferences/options")).Json()).GetProperty("maxStreamingServices").GetInt32());
    }

    [Fact]
    public async Task Saving_replaces_and_cleans_the_lists()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);

        var saved = await client.PutAsJsonAsync("/api/users/me/preferences", new
        {
            interests = new[] { "Outdoors", "food", "food" },
            cuisines = new[] { "south-indian", " biryani " },
            movieGenres = new[] { "thriller", "science-fiction" },
            movieLanguages = new[] { "TE", "ko" },
        });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var body = await (await client.GetAsync("/api/users/me/preferences")).Json();
        Assert.Equal(["outdoors", "food"], Strings(body.GetProperty("interests")));
        Assert.Equal(["south-indian", "biryani"], Strings(body.GetProperty("cuisines")));
        Assert.Equal(["thriller", "science-fiction"], Strings(body.GetProperty("movieGenres")));
        Assert.Equal(["te", "ko"], Strings(body.GetProperty("movieLanguages")));
        Assert.NotEqual(JsonValueKind.Null, body.GetProperty("updatedAt").ValueKind);

        // A later save replaces everything; a missing list clears it.
        (await client.PutAsJsonAsync("/api/users/me/preferences", new { interests = new[] { "music" } })).EnsureSuccessStatusCode();
        body = await (await client.GetAsync("/api/users/me/preferences")).Json();
        Assert.Equal(["music"], Strings(body.GetProperty("interests")));
        Assert.Empty(body.GetProperty("cuisines").EnumerateArray());
    }

    [Fact]
    public async Task Unknown_or_too_many_choices_are_rejected_per_field()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);

        var response = await client.PutAsJsonAsync("/api/users/me/preferences", new
        {
            interests = new[] { "food", "snacks", "movies", "outdoors", "active", "culture", "music", "games", "creative", "wellness", "learning" },
            cuisines = new[] { "martian" },
            movieGenres = new[] { "<script>" },
            movieLanguages = new[] { "fr" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Json()).GetProperty("errors");
        Assert.Equal("Choose at most 10.", errors.GetProperty("interests")[0].GetString());
        Assert.Contains("martian", errors.GetProperty("cuisines")[0].GetString());
        Assert.True(errors.TryGetProperty("movieGenres", out _));
        Assert.True(errors.TryGetProperty("movieLanguages", out _));
    }

    [Fact]
    public async Task Saved_interests_are_the_default_for_recommendations()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        (await client.PutAsJsonAsync("/api/users/me/preferences", new { interests = new[] { "outdoors" } })).EnsureSuccessStatusCode();

        var body = await (await client.PostAsJsonAsync("/api/discovery/recommend",
            new { occasion = "weekend", country = "IN", timeZone = "Asia/Kolkata", limit = 50 })).Json();

        Assert.Equal(["outdoors"], Strings(body.GetProperty("criteria").GetProperty("interests")));
        Assert.Contains("Using the interests from your preferences: Outdoors.", Strings(body.GetProperty("assumptions")));
        Assert.Contains(body.GetProperty("results").EnumerateArray(),
            r => Strings(r.GetProperty("matchReasons")).Any(m => m.StartsWith("Matches your interests", StringComparison.Ordinal)));

        // Interests picked for this search win over the saved ones.
        var picked = await (await client.PostAsJsonAsync("/api/discovery/recommend",
            new { occasion = "weekend", country = "IN", timeZone = "Asia/Kolkata", interests = new[] { "food" } })).Json();
        Assert.Equal(["food"], Strings(picked.GetProperty("criteria").GetProperty("interests")));
        Assert.DoesNotContain(Strings(picked.GetProperty("assumptions")), a => a.Contains("your preferences"));
    }

    private static List<string> Codes(JsonElement options) => [.. options.EnumerateArray().Select(o => o.GetProperty("code").GetString()!)];

    private static List<string> Strings(JsonElement array) => [.. array.EnumerateArray().Select(s => s.GetString()!)];
}
