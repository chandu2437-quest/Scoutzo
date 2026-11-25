using System.Net.Http.Json;
using System.Text.Json;

namespace Scoutzo.Api.Tests.Database;

/// <summary>The migration seeds the same ideas the in-memory source serves, and the filters translate to SQL.</summary>
[Collection(SqlServerCollection.Name)]
public class ExperiencesDatabaseTests(SqlServerFixture db)
{
    [Fact]
    public async Task Database_serves_the_same_seeded_ideas_as_memory()
    {
        using var memory = new ScoutzoApiFactory();
        var fromDb = await db.Factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/experiences?pageSize=100");
        var fromMemory = await memory.CreateClient().GetFromJsonAsync<JsonElement>("/api/experiences?pageSize=100");

        Assert.Equal(Ids(fromMemory), Ids(fromDb));
        Assert.Equal(fromMemory.GetProperty("items")[0].GetRawText(), fromDb.GetProperty("items")[0].GetRawText());
    }

    [Fact]
    public async Task Filters_and_search_work_in_sql()
    {
        var body = await db.Factory.CreateClient().GetFromJsonAsync<JsonElement>(
            "/api/experiences?occasion=weekend&setting=out&goodFor=family&country=US&q=TRIP");

        var titles = body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ToList();
        Assert.Contains("Day trip to a nearby town", titles);
        Assert.All(body.GetProperty("items").EnumerateArray(), i => Assert.Equal("out", i.GetProperty("setting").GetString()));
    }

    [Fact]
    public async Task Database_serves_the_same_templates_as_memory()
    {
        using var memory = new ScoutzoApiFactory();
        var fromDb = await db.Factory.CreateClient().GetStringAsync("/api/experiences/templates");
        var fromMemory = await memory.CreateClient().GetStringAsync("/api/experiences/templates");

        Assert.Equal(fromMemory, fromDb);
        Assert.Equal(6, JsonDocument.Parse(fromDb).RootElement.GetArrayLength());
    }

    private static List<Guid> Ids(JsonElement page) =>
        [.. page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid())];
}
