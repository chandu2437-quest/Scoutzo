using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BingeRadar.Api.Tests;

public class CatalogEndpointsTests(BingeRadarApiFactory factory) : IClassFixture<BingeRadarApiFactory>
{
    // One of the stub's fixed ids (The Matrix).
    private const string KnownItemId = "01933b5e-0000-7000-8000-000000000005";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task List_items_returns_a_paged_result_of_summaries()
    {
        var body = await GetJson("/api/catalog/items");

        Assert.Equal(1, body.GetProperty("page").GetInt32());
        Assert.Equal(24, body.GetProperty("pageSize").GetInt32());
        Assert.True(body.GetProperty("totalCount").GetInt32() > 0);
        var item = body.GetProperty("items")[0];
        AssertHasProperties(item, "id", "kind", "title", "originalTitle", "originalLanguage", "releaseYear", "posterPath", "voteAverage", "genres");
    }

    [Fact]
    public async Task List_items_applies_filters_and_sort()
    {
        var body = await GetJson("/api/catalog/items?language=te&genre=thriller&yearFrom=2020&minRating=7&sort=rating&page=1&pageSize=5");

        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, i =>
        {
            Assert.Equal("te", i.GetProperty("originalLanguage").GetString());
            Assert.Contains("thriller", i.GetProperty("genres").EnumerateArray().Select(g => g.GetString()));
            Assert.True(i.GetProperty("releaseYear").GetInt32() >= 2020);
        });
    }

    [Fact]
    public async Task List_items_filters_by_release_date_range()
    {
        var body = await GetJson("/api/catalog/items?releasedFrom=2021-01-01&releasedTo=2021-12-31&sort=newest");

        var titles = body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ToList();
        Assert.Equal(["Squid Game", "Drishyam 2"], titles);
    }

    [Theory]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    [InlineData("yearFrom=2024&yearTo=2020")]
    [InlineData("minRating=11")]
    [InlineData("sort=bogus")]
    [InlineData("yearFrom=abc")]
    [InlineData("language=telugu")]
    [InlineData("releasedFrom=2024-01-01&releasedTo=2020-01-01")]
    [InlineData("releasedTo=yesterday")]
    public async Task List_items_rejects_invalid_input_with_400(string query)
    {
        var response = await _client.GetAsync($"/api/catalog/items?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_item_returns_details()
    {
        var body = await GetJson($"/api/catalog/items/{KnownItemId}");

        Assert.Equal(KnownItemId, body.GetProperty("id").GetString());
        AssertHasProperties(body, "overview", "releaseDate", "runtimeMinutes", "backdropPath", "voteCount", "externalIds", "terms", "attributes");
        Assert.Equal("movie:603", body.GetProperty("externalIds").GetProperty("tmdb").GetString());
        var term = body.GetProperty("terms")[0];
        AssertHasProperties(term, "vocabulary", "code", "displayName", "source", "confidence");
        Assert.Equal("provider", term.GetProperty("source").GetString());
    }

    [Fact]
    public async Task Get_unknown_item_returns_404_problem_details()
    {
        var response = await _client.GetAsync($"/api/catalog/items/{Guid.Empty}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Get_kinds_returns_movie_and_series()
    {
        var body = await GetJson("/api/catalog/kinds");

        var codes = body.EnumerateArray().Select(k => k.GetProperty("code").GetString()).ToList();
        Assert.Contains("movie", codes);
        Assert.Contains("series", codes);
        AssertHasProperties(body[0], "code", "displayName");
    }

    [Fact]
    public async Task Get_vocabularies_returns_the_taxonomy()
    {
        var body = await GetJson("/api/catalog/vocabularies");

        var codes = body.EnumerateArray().Select(v => v.GetProperty("code").GetString()).ToList();
        Assert.Equal(["genre", "mood", "pacing", "theme", "tone", "audience"], codes);
        AssertHasProperties(body[0], "code", "displayName", "description");
    }

    [Fact]
    public async Task Get_vocabulary_terms_returns_terms()
    {
        var body = await GetJson("/api/catalog/vocabularies/pacing/terms");

        Assert.Contains("slow-burn", body.EnumerateArray().Select(t => t.GetProperty("code").GetString()));
        AssertHasProperties(body[0], "code", "displayName");
    }

    [Fact]
    public async Task Get_unknown_vocabulary_terms_returns_404()
    {
        var response = await _client.GetAsync("/api/catalog/vocabularies/nope/terms");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_lists_every_catalog_endpoint()
    {
        var paths = (await GetJson("/openapi/v1.json")).GetProperty("paths");

        foreach (var path in new[]
                 {
                     "/api/catalog/items", "/api/catalog/items/{id}", "/api/catalog/kinds",
                     "/api/catalog/vocabularies", "/api/catalog/vocabularies/{code}/terms",
                 })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"{path} is missing from the OpenAPI document.");
        }
    }

    private async Task<JsonElement> GetJson(string url)
    {
        var response = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static void AssertHasProperties(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            Assert.True(element.TryGetProperty(name, out _), $"Expected property '{name}' in {element}.");
        }
    }
}
