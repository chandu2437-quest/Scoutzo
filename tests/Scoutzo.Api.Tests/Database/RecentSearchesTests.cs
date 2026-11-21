using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class RecentSearchesTests(SqlServerFixture db)
{
    [Fact]
    public async Task Searches_are_remembered_newest_first_without_duplicates_and_capped_at_20()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);

        for (var i = 0; i < 22; i++)
        {
            (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "movie", value = $"search {i}" })).EnsureSuccessStatusCode();
        }

        (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "movie", value = "search 5" })).EnsureSuccessStatusCode();

        var items = (await (await client.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(20, items.Count);
        Assert.Equal("search 5", items[0].GetProperty("value").GetString()); // a repeat moves to the top
        Assert.Single(items, i => i.GetProperty("value").GetString() == "search 5");
        Assert.DoesNotContain(items, i => i.GetProperty("value").GetString() == "search 0"); // the oldest fell off
    }

    [Fact]
    public async Task Searches_can_be_deleted_one_by_one_or_all()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "idea", value = Guid.NewGuid().ToString(), label = "Sunset picnic" })).EnsureSuccessStatusCode();
        (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "movie", value = "RRR" })).EnsureSuccessStatusCode();

        var items = (await (await client.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/users/me/recent-searches/{items[0].GetProperty("id").GetGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/users/me/recent-searches/{Guid.NewGuid()}")).StatusCode);
        Assert.Single((await (await client.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/users/me/recent-searches")).StatusCode);
        Assert.Empty((await (await client.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Recent_searches_are_private_and_validated()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.Create(db.Factory).GetAsync("/api/users/me/recent-searches")).StatusCode);

        var client = await ApiClient.SignedInAsync(db.Factory);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "password", value = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "movie", value = new string('a', 201) })).StatusCode);

        // Another user's list is separate.
        (await client.PostAsJsonAsync("/api/users/me/recent-searches", new { kind = "movie", value = "mine" })).EnsureSuccessStatusCode();
        var other = await ApiClient.SignedInAsync(db.Factory);
        Assert.Empty((await (await other.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Place_searches_are_remembered_and_shape_the_home_food_row()
    {
        var fake = new HomePlacesTests.FakePlaces();
        using var app = db.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddScoped<IPlacesProvider>(_ => fake)));
        var client = ApiClient.Create(app);
        (await client.PostAsJsonAsync("/api/auth/register", ApiClient.Account(ApiClient.NewEmail()))).EnsureSuccessStatusCode();

        var view = (await (await client.GetAsync("/api/experiences?q=dinner%20with%20a%20view")).Json()).GetProperty("items")[0].GetProperty("id").GetGuid();
        (await client.PostAsJsonAsync("/api/discovery/places",
            new { experienceId = view, country = "IN", city = "Hyderabad", area = "Gachibowli", cuisine = "south-indian" })).EnsureSuccessStatusCode();

        var items = (await (await client.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray().ToList();
        Assert.Contains(items, i => i.GetProperty("kind").GetString() == "cuisine" && i.GetProperty("value").GetString() == "south-indian"
                                    && i.GetProperty("label").GetString() == "South Indian");
        Assert.Contains(items, i => i.GetProperty("kind").GetString() == "area" && i.GetProperty("value").GetString() == "Gachibowli");

        // Home's food row at a meal time picks that cuisine up (a zone where it's lunch or dinner right now).
        var zone = MealTimeZone();
        var home = await (await client.PostAsJsonAsync("/api/discovery/home-places",
            new { kind = "food", country = "IN", city = "Hyderabad", timeZone = zone })).Json();
        Assert.Contains("South Indian", fake.Last!.TextQuery);
        Assert.StartsWith("South Indian", home.GetProperty("title").GetString());
        Assert.Contains("You recently looked for South Indian.", home.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()));

        // Signed out, nothing is remembered.
        var anonymous = ApiClient.Create(app);
        (await anonymous.PostAsJsonAsync("/api/discovery/places",
            new { experienceId = view, country = "IN", city = "Hyderabad", cuisine = "chinese" })).EnsureSuccessStatusCode();
        Assert.DoesNotContain((await (await client.GetAsync("/api/users/me/recent-searches")).Json()).GetProperty("items").EnumerateArray(),
            i => i.GetProperty("value").GetString() == "chinese");
    }

    /// <summary>An IANA zone where the local hour is currently lunch (11–14) or dinner (18–22).</summary>
    private static string MealTimeZone() =>
        TimeZoneInfo.GetSystemTimeZones()
            .Where(z => z.HasIanaId && z.Id.Contains('/'))
            .First(z => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, z).Hour is >= 11 and < 15 or >= 18 and < 23)
            .Id;
}
