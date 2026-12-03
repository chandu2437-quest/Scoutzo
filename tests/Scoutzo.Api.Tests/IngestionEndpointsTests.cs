using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Scoutzo.Api.Tests;

public class IngestionEndpointsTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public async Task Admin_endpoints_require_the_admin_key()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");

        var response = await client.PostAsync("/api/admin/ingestion/tmdb/movie/603", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Import_returns_503_when_TMDB_is_not_configured()
    {
        var response = await AdminClient().PostAsync("/api/admin/ingestion/tmdb/movie/603", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("TMDB is not configured", (await Problem(response)).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Import_returns_503_when_no_database_is_configured()
    {
        using var withToken = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration(c =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["Tmdb:ReadAccessToken"] = "test-token" })));
        var client = withToken.CreateClient();
        client.DefaultRequestHeaders.Add("X-Admin-Key", ScoutzoApiFactory.AdminKey);

        var response = await client.PostAsync("/api/admin/ingestion/tmdb/tv/94796", null);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("No database configured", (await Problem(response)).GetProperty("title").GetString());
    }

    [Theory]
    [InlineData("/api/admin/ingestion/tmdb/book/603")]
    public async Task Import_rejects_an_unknown_media_type(string path)
    {
        var response = await AdminClient().PostAsync(path, null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_route_requires_a_positive_numeric_id()
    {
        var response = await AdminClient().PostAsync("/api/admin/ingestion/tmdb/movie/0", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ "pages": 1 }""")]
    [InlineData("""{ "mediaType": "movie", "pages": 0 }""")]
    [InlineData("""{ "mediaType": "movie", "pages": 21 }""")]
    [InlineData("""{ "mediaType": "tv", "originalLanguage": "telugu" }""")]
    [InlineData("""{ "mediaType": "tv", "releasedFrom": "2024-01-01", "releasedTo": "2020-01-01" }""")]
    [InlineData("""{ "mediaType": "book" }""")]
    public async Task Discover_rejects_invalid_requests_with_400(string json)
    {
        var response = await AdminClient().PostAsync("/api/admin/ingestion/tmdb/discover",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ "pages": 1 }""")]
    [InlineData("""{ "country": "GB" }""")]
    [InlineData("""{ "country": "IN", "pages": 0 }""")]
    [InlineData("""{ "country": "IN", "pages": 11 }""")]
    public async Task Theatrical_import_rejects_invalid_requests_with_400(string json)
    {
        var response = await AdminClient().PostAsync("/api/admin/ingestion/tmdb/theatrical",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Theatrical_import_returns_503_when_TMDB_is_not_configured()
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/ingestion/tmdb/theatrical", new { country = "IN" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("""{ }""")]
    [InlineData("""{ "country": "GB" }""")]
    [InlineData("""{ "country": "IN", "pages": 0 }""")]
    [InlineData("""{ "country": "IN", "pages": 11 }""")]
    public async Task Streaming_import_rejects_invalid_requests_with_400(string json)
    {
        var response = await AdminClient().PostAsync("/api/admin/ingestion/tmdb/streaming",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Streaming_import_returns_503_when_TMDB_is_not_configured()
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/ingestion/tmdb/streaming", new { country = "IN" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Discover_returns_503_when_TMDB_is_not_configured()
    {
        var response = await AdminClient().PostAsJsonAsync("/api/admin/ingestion/tmdb/discover",
            new { mediaType = "movie", originalLanguage = "te", pages = 1 });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_documents_the_ingestion_endpoints_with_the_admin_header()
    {
        var doc = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var paths = doc.GetProperty("paths");

        Assert.True(paths.TryGetProperty("/api/admin/ingestion/tmdb/{mediaType}/{tmdbId}", out var importOne));
        Assert.True(paths.TryGetProperty("/api/admin/ingestion/tmdb/discover", out _));
        var parameters = importOne.GetProperty("post").GetProperty("parameters").EnumerateArray();
        Assert.Contains(parameters, p => p.GetProperty("name").GetString() == "X-Admin-Key");
    }

    private HttpClient AdminClient()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Admin-Key", ScoutzoApiFactory.AdminKey);
        return client;
    }

    private static async Task<JsonElement> Problem(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
