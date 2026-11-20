using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BingeRadar.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class CollectionsTests(SqlServerFixture db)
{
    [Fact]
    public async Task Collections_require_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.Create(db.Factory).GetAsync("/api/collections")).StatusCode);
    }

    [Fact]
    public async Task Every_user_starts_with_a_watchlist()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);

        var collections = (await (await client.GetAsync("/api/collections")).Json()).EnumerateArray().ToList();

        var watchlist = Assert.Single(collections);
        Assert.Equal("Watchlist", watchlist.GetProperty("name").GetString());
        Assert.True(watchlist.GetProperty("isDefault").GetBoolean());
        Assert.Equal(0, watchlist.GetProperty("itemCount").GetInt32());
    }

    [Fact]
    public async Task Save_list_and_remove_a_title()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var watchlist = await WatchlistId(client);

        var saved = await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "title", itemId = db.TitleId });
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "title", itemId = db.TitleId })).StatusCode);

        var details = await (await client.GetAsync($"/api/collections/{watchlist}")).Json();
        var item = Assert.Single(details.GetProperty("items").GetProperty("items").EnumerateArray());
        Assert.Equal("RRR", item.GetProperty("title").GetString());
        Assert.Equal("/poster.jpg", item.GetProperty("posterPath").GetString());
        Assert.Equal(1, details.GetProperty("collection").GetProperty("itemCount").GetInt32());

        var membership = await (await client.GetAsync($"/api/collections/membership?itemType=title&itemId={db.TitleId}")).Json();
        Assert.True(Assert.Single(membership.EnumerateArray()).GetProperty("contains").GetBoolean());

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/collections/{watchlist}/items/title/{db.TitleId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/collections/{watchlist}/items/title/{db.TitleId}")).StatusCode);
    }

    [Fact]
    public async Task Unknown_titles_and_experiences_cannot_be_saved()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var watchlist = await WatchlistId(client);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "title", itemId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "experience", itemId = db.TitleId })).StatusCode);
    }

    [Fact]
    public async Task Seeded_experiences_can_be_saved_next_to_titles()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var watchlist = await WatchlistId(client);
        var ideas = await (await client.GetAsync("/api/experiences?occasion=date-night&pageSize=1")).Json();
        var idea = ideas.GetProperty("items")[0];
        var ideaId = idea.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "experience", itemId = ideaId })).StatusCode);
        Assert.Equal(HttpStatusCode.Created,
            (await client.PostAsJsonAsync($"/api/collections/{watchlist}/items", new { itemType = "title", itemId = db.TitleId })).StatusCode);

        var items = (await (await client.GetAsync($"/api/collections/{watchlist}")).Json()).GetProperty("items").GetProperty("items").EnumerateArray().ToList();
        var saved = Assert.Single(items, i => i.GetProperty("itemType").GetString() == "experience");
        Assert.Equal(idea.GetProperty("title").GetString(), saved.GetProperty("title").GetString());
        Assert.Equal("experience", saved.GetProperty("kind").GetString());
        Assert.Equal(idea.GetProperty("summary").GetString(), saved.GetProperty("summary").GetString());
        Assert.Contains(items, i => i.GetProperty("itemType").GetString() == "title");

        var membership = await (await client.GetAsync($"/api/collections/membership?itemType=experience&itemId={ideaId}")).Json();
        Assert.True(membership.EnumerateArray().Single(c => c.GetProperty("isDefault").GetBoolean()).GetProperty("contains").GetBoolean());
    }

    [Fact]
    public async Task Named_collections_can_be_created_renamed_and_deleted_but_not_the_watchlist()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        var watchlist = await WatchlistId(client);

        var created = await client.PostAsJsonAsync("/api/collections", new { name = "Weekend binge" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Json()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/collections", new { name = "Weekend binge" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/collections", new { name = " " })).StatusCode);

        var renamed = await (await client.PatchAsJsonAsync($"/api/collections/{id}", new { name = "Friday movie night" })).Json();
        Assert.Equal("Friday movie night", renamed.GetProperty("name").GetString());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync($"/api/collections/{watchlist}", new { name = "Mine" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.DeleteAsync($"/api/collections/{watchlist}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/collections/{id}")).StatusCode);
    }

    [Fact]
    public async Task Collection_limit_is_enforced_with_a_limit_reached_code()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);
        await WatchlistId(client); // the Watchlist counts towards the limit (4 in tests)

        for (var i = 1; i <= 3; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/collections", new { name = $"List {i}" })).StatusCode);
        }

        var response = await client.PostAsJsonAsync("/api/collections", new { name = "One too many" });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("limit_reached", (await response.Json()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Other_users_collections_are_invisible()
    {
        var alice = await ApiClient.SignedInAsync(db.Factory);
        var bob = await ApiClient.SignedInAsync(db.Factory);
        var aliceList = (await (await alice.PostAsJsonAsync("/api/collections", new { name = "Private" })).Json()).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/collections/{aliceList}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await bob.PostAsJsonAsync($"/api/collections/{aliceList}/items", new { itemType = "title", itemId = db.TitleId })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.PatchAsJsonAsync($"/api/collections/{aliceList}", new { name = "Mine now" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.DeleteAsync($"/api/collections/{aliceList}")).StatusCode);
        Assert.DoesNotContain((await (await bob.GetAsync("/api/collections")).Json()).EnumerateArray(),
            c => c.GetProperty("id").GetGuid() == aliceList);
    }

    private static async Task<Guid> WatchlistId(HttpClient client)
    {
        var collections = await (await client.GetAsync("/api/collections")).Json();
        return collections.EnumerateArray().Single(c => c.GetProperty("isDefault").GetBoolean()).GetProperty("id").GetGuid();
    }
}
