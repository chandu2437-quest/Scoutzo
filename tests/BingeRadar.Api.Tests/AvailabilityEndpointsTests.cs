using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BingeRadar.Api.Tests;

public class AvailabilityEndpointsTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string MatrixId = "01933b5e-0000-7000-8000-000000000005";
    private const string VikramId = "01933b5e-0000-7000-8000-000000000008";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Item_availability_returns_offers_with_provenance()
    {
        var body = await GetJson($"/api/availability/items/{MatrixId}?country=us");

        Assert.Equal(MatrixId, body.GetProperty("itemId").GetString());
        Assert.Equal("US", body.GetProperty("country").GetString());
        var offers = body.GetProperty("offers").EnumerateArray().ToList();
        Assert.NotEmpty(offers);
        Assert.All(offers, o => AssertHasProperties(o,
            "providerId", "providerName", "accessType", "price", "currency", "quality", "deepLink",
            "availableFrom", "availableFromKind", "leavingOn", "leavingKind", "source", "lastVerifiedAt"));

        var rent = offers.First(o => o.GetProperty("accessType").GetString() == "rent");
        Assert.Equal(JsonValueKind.Number, rent.GetProperty("price").ValueKind);
        Assert.Equal("USD", rent.GetProperty("currency").GetString());

        var leaving = offers.First(o => o.GetProperty("leavingOn").ValueKind != JsonValueKind.Null);
        Assert.Contains(leaving.GetProperty("leavingKind").GetString(), new[] { "confirmed", "predicted" });
    }

    [Fact]
    public async Task Item_availability_is_regional()
    {
        var us = await GetJson($"/api/availability/items/{VikramId}?country=US");
        var india = await GetJson($"/api/availability/items/{VikramId}?country=IN");

        Assert.Empty(us.GetProperty("offers").EnumerateArray());
        Assert.NotEmpty(india.GetProperty("offers").EnumerateArray());
    }

    [Fact]
    public async Task Item_availability_for_unknown_item_is_404()
    {
        var response = await _client.GetAsync($"/api/availability/items/{Guid.Empty}?country=US");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/availability/items/01933b5e-0000-7000-8000-000000000005")]
    [InlineData("/api/availability/items/01933b5e-0000-7000-8000-000000000005?country=GB")]
    [InlineData("/api/availability/providers")]
    [InlineData("/api/availability/changes?country=US&type=removed")]
    [InlineData("/api/availability/changes?country=US&since=yesterday")]
    [InlineData("/api/availability/changes?country=US&pageSize=0")]
    public async Task Invalid_input_is_400(string url)
    {
        var response = await _client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Providers_lists_the_country_catalog()
    {
        var body = await GetJson("/api/availability/providers?country=IN");

        var providers = body.EnumerateArray().ToList();
        Assert.Contains(providers, p => p.GetProperty("id").GetString() == "jiohotstar");
        AssertHasProperties(providers[0], "id", "name", "logoPath", "accessTypes");
    }

    [Fact]
    public async Task Changes_lists_additions_and_departures()
    {
        var body = await GetJson("/api/availability/changes?country=US&since=2026-11-01");

        var changes = body.GetProperty("items").EnumerateArray().ToList();
        AssertHasProperties(changes[0], "itemId", "title", "providerId", "providerName", "changeType", "effectiveDate", "dateKind", "observedAt");
        Assert.Contains(changes, c => c.GetProperty("changeType").GetString() == "added");
        Assert.Contains(changes, c => c.GetProperty("changeType").GetString() == "leaving");
    }

    [Fact]
    public async Task Leaving_changes_are_soonest_first()
    {
        var body = await GetJson("/api/availability/changes?country=US&since=2026-11-01&type=Leaving");

        var dates = body.GetProperty("items").EnumerateArray().Select(c => c.GetProperty("effectiveDate").GetString()!).ToList();
        Assert.NotEmpty(dates);
        Assert.Equal(dates.Order(StringComparer.Ordinal), dates);
    }

    [Fact]
    public async Task OpenApi_document_lists_availability_and_reference_endpoints()
    {
        var paths = (await GetJson("/openapi/v1.json")).GetProperty("paths");

        foreach (var path in new[]
                 {
                     "/api/availability/items/{itemId}", "/api/availability/providers", "/api/availability/changes", "/api/markets",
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
