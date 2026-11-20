using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BingeRadar.Api.Tests;

/// <summary>Without a database the Releases module returns empty results (it never invents release dates).</summary>
public class ReleasesEndpointsTests(BingeRadarApiFactory factory) : IClassFixture<BingeRadarApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Calendar_returns_a_paged_result()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>(
            "/api/releases/calendar?country=in&channel=theatrical&from=2026-11-01&to=2026-12-31&order=desc&language=te");

        Assert.Equal(1, body.GetProperty("page").GetInt32());
        Assert.Equal(24, body.GetProperty("pageSize").GetInt32());
        Assert.Equal(JsonValueKind.Array, body.GetProperty("items").ValueKind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("country=GB")]
    [InlineData("country=IN&channel=radio")]
    [InlineData("country=IN&order=random")]
    [InlineData("country=IN&from=2026-12-01&to=2026-11-01")]
    [InlineData("country=IN&from=2026-01-01&to=2027-06-01")]
    [InlineData("country=IN&language=telugu")]
    [InlineData("country=IN&pageSize=0")]
    public async Task Calendar_rejects_invalid_input_with_400(string query)
    {
        var response = await _client.GetAsync($"/api/releases/calendar?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Item_releases_return_the_country_and_a_list()
    {
        var body = await _client.GetFromJsonAsync<JsonElement>("/api/releases/items/01933b5e-0000-7000-8000-000000000002?country=IN");

        Assert.Equal("IN", body.GetProperty("country").GetString());
        Assert.Equal(JsonValueKind.Array, body.GetProperty("releases").ValueKind);
    }

    [Fact]
    public async Task Item_releases_require_a_supported_country()
    {
        var response = await _client.GetAsync("/api/releases/items/01933b5e-0000-7000-8000-000000000002");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_documents_the_releases_endpoints()
    {
        var paths = (await _client.GetFromJsonAsync<JsonElement>("/openapi/v1.json")).GetProperty("paths");

        Assert.True(paths.TryGetProperty("/api/releases/calendar", out _));
        Assert.True(paths.TryGetProperty("/api/releases/items/{itemId}", out _));
        Assert.True(paths.TryGetProperty("/api/admin/ingestion/tmdb/theatrical", out _));
    }
}
