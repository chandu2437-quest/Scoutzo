using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BingeRadar.Api.Tests;

/// <summary>Without a database the Experiences module serves its seeded editorial ideas from memory.</summary>
public class ExperiencesEndpointsTests(BingeRadarApiFactory factory) : IClassFixture<BingeRadarApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Occasions_are_the_homepage_cards_in_order()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/api/experiences/occasions");

        var codes = body.EnumerateArray().Select(o => o.GetProperty("code").GetString()).ToList();
        Assert.Equal(["tonight", "weekend", "movie-night", "date-night", "stay-in", "vacation", "surprise-me"], codes);
        Assert.True(body.EnumerateArray().Last().GetProperty("isDiscoveryMode").GetBoolean());
    }

    [Fact]
    public async Task Tags_list_categories_and_good_for()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/api/experiences/tags");

        Assert.Contains(body.GetProperty("categories").EnumerateArray(), c => c.GetProperty("code").GetString() == "food");
        Assert.Contains(body.GetProperty("goodFor").EnumerateArray(), c => c.GetProperty("code").GetString() == "couple");
    }

    [Theory]
    [InlineData("tonight")]
    [InlineData("weekend")]
    [InlineData("movie-night")]
    [InlineData("date-night")]
    [InlineData("stay-in")]
    [InlineData("vacation")]
    public async Task Every_occasion_has_ideas_and_every_idea_carries_that_occasion(string occasion)
    {
        var body = await _client.GetFromJsonAsync<JsonElement>($"/api/experiences?occasion={occasion}&country=IN&pageSize=100");

        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.True(items.Count >= 3, $"{occasion} has only {items.Count} ideas");
        Assert.All(items, i => Assert.Contains(occasion, i.GetProperty("occasions").EnumerateArray().Select(o => o.GetString())));
        Assert.All(items, i => Assert.Equal("idea", i.GetProperty("type").GetString()));
    }

    [Fact]
    public async Task Tonight_has_snack_ideas()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/api/experiences?occasion=tonight&category=snacks");

        var slugs = body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("slug").GetString()).ToList();
        Assert.Contains("street-food-snack-run", slugs);
        Assert.Contains("tea-and-evening-snacks", slugs);
    }

    [Fact]
    public async Task Filters_combine()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/api/experiences?occasion=stay-in&setting=atHome&goodFor=family&category=games");

        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, i =>
        {
            Assert.Equal("atHome", i.GetProperty("setting").GetString());
            Assert.Contains("games", i.GetProperty("categories").EnumerateArray().Select(c => c.GetString()));
            Assert.Contains("family", i.GetProperty("goodFor").EnumerateArray().Select(c => c.GetString()));
        });
    }

    [Fact]
    public async Task Surprise_me_mixes_occasions_and_pages_without_duplicates()
    {
        var first = await _client.GetFromJsonAsync<JsonElement>("/api/experiences?occasion=surprise-me&pageSize=10");
        var second = await _client.GetFromJsonAsync<JsonElement>("/api/experiences?occasion=surprise-me&pageSize=10&page=2");

        var ids = first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray())
            .Select(i => i.GetProperty("id").GetGuid()).ToList();
        Assert.Equal(20, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var all = await _client.GetFromJsonAsync<JsonElement>("/api/experiences?pageSize=100");
        Assert.Equal(all.GetProperty("totalCount").GetInt32(), first.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Details_are_editorial_with_no_price_and_a_source()
    {
        var list = await _client.GetFromJsonAsync<JsonElement>("/api/experiences?q=dinner and a movie");
        var id = list.GetProperty("items")[0].GetProperty("id").GetGuid();

        var details = await _client.GetFromJsonAsync<JsonElement>($"/api/experiences/{id}");

        Assert.Equal("Dinner and a movie", details.GetProperty("experience").GetProperty("title").GetString());
        Assert.True(details.GetProperty("isEditorial").GetBoolean());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("price").ValueKind);
        Assert.Equal("quest", details.GetProperty("source").GetProperty("provider").GetString());
        Assert.False(string.IsNullOrWhiteSpace(details.GetProperty("description").GetString()));
    }

    [Fact]
    public async Task Unknown_experience_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/experiences/{Guid.NewGuid()}")).StatusCode);
    }

    [Theory]
    [InlineData("occasion=brunch")]
    [InlineData("category=sleeping")]
    [InlineData("goodFor=pets")]
    [InlineData("setting=space")]
    [InlineData("country=India")]
    [InlineData("pageSize=101")]
    public async Task Invalid_filters_are_400(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync($"/api/experiences?{query}")).StatusCode);
    }
}
