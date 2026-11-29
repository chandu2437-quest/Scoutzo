using System.Net.Http.Json;
using System.Text.Json;

namespace Scoutzo.Api.Tests.Database;

/// <summary>
/// The migration seeds the same catalogue the in-memory source serves, and "within reach of here" runs in SQL Server
/// (geography.STDistance) with the same answer as the in-memory great-circle distance.
/// </summary>
[Collection(SqlServerCollection.Name)]
public class TravelDatabaseTests(SqlServerFixture db)
{
    [Theory]
    [InlineData("US")]
    [InlineData("IN")]
    public async Task Database_serves_the_same_catalogue_as_memory(string country)
    {
        using var memory = new ScoutzoApiFactory();
        var fromDb = await db.Factory.CreateClient().GetFromJsonAsync<JsonElement>($"/api/trips/destinations?country={country}");
        var fromMemory = await memory.CreateClient().GetFromJsonAsync<JsonElement>($"/api/trips/destinations?country={country}");

        Assert.Equal(Slugs(fromMemory).Order(StringComparer.Ordinal), Slugs(fromDb).Order(StringComparer.Ordinal));
        var one = fromMemory[0].GetProperty("slug").GetString();
        var same = fromDb.EnumerateArray().Single(d => d.GetProperty("slug").GetString() == one);
        Assert.Equal(fromMemory[0].GetProperty("styles").GetRawText(), same.GetProperty("styles").GetRawText());
        Assert.Equal(fromMemory[0].GetProperty("bestMonths").GetRawText(), same.GetProperty("bestMonths").GetRawText());
        Assert.Equal(fromMemory[0].GetProperty("latitude").GetDouble(), same.GetProperty("latitude").GetDouble(), 6);
        Assert.Equal(fromMemory[0].GetProperty("longitude").GetDouble(), same.GetProperty("longitude").GetDouble(), 6);
    }

    [Theory]
    [InlineData("US", "Dallas", 4)]
    [InlineData("US", "Denver", 2)]
    [InlineData("IN", "Hyderabad", 3)]
    public async Task Spatial_search_in_sql_matches_the_in_memory_distances(string country, string city, int days)
    {
        using var memory = new ScoutzoApiFactory();
        var body = new { country, origin = new { city }, days, people = 2, mode = "drive", sort = "travelTime", startDate = new DateOnly(2026, 11, 27) };

        var fromDb = await DiscoverAsync(db.Factory.CreateClient(), body);
        var fromMemory = await DiscoverAsync(memory.CreateClient(), body);

        var sql = Reach(fromDb);
        var inMemory = Reach(fromMemory);
        Assert.NotEmpty(sql);
        Assert.Equal(inMemory.Keys.Order(StringComparer.Ordinal), sql.Keys.Order(StringComparer.Ordinal));
        // SQL Server measures on the WGS 84 ellipsoid, memory on a sphere: within 0.5% of each other.
        Assert.All(sql, d => Assert.InRange(d.Value, inMemory[d.Key] * 0.995 - 1, inMemory[d.Key] * 1.005 + 1));
    }

    private static async Task<JsonElement> DiscoverAsync(HttpClient client, object body)
    {
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        var response = await client.PostAsJsonAsync("/api/trips/discover", body);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Dictionary<string, double> Reach(JsonElement trip) =>
        trip.GetProperty("candidates").EnumerateArray().Concat(trip.GetProperty("nearMisses").EnumerateArray())
            .ToDictionary(c => c.GetProperty("destination").GetProperty("slug").GetString()!, c => c.GetProperty("travel").GetProperty("distanceKm").GetDouble());

    private static IEnumerable<string> Slugs(JsonElement list) => list.EnumerateArray().Select(d => d.GetProperty("slug").GetString()!);
}
