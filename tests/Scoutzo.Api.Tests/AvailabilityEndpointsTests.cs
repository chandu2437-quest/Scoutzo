using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests;

/// <summary>Availability without a database: offers come live from the feed (no history), and nothing is ever invented.</summary>
public class AvailabilityEndpointsTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    // Sample catalog titles: RRR (tmdb movie:579974).
    private const string RrrId = "01933b5e-0000-7000-8000-000000000002";

    [Fact]
    public async Task Without_a_feed_nothing_is_shown()
    {
        var response = await factory.CreateClient().GetAsync($"/api/availability/items/{RrrId}?country=IN");

        // No source covers the title: the web says "not connected" rather than guessing.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Offers_come_from_the_feed_per_country_with_provenance()
    {
        var feed = new FakeWatchProviderFeed();
        feed.Listings["movie:579974"] = FakeWatchProviderFeed.Listing(
            ("IN", "8", "Netflix", WatchOfferKind.Subscription),
            ("IN", "2", "Apple TV", WatchOfferKind.Rent),
            ("US", "8", "Netflix", WatchOfferKind.Subscription),
            ("GB", "8", "Netflix", WatchOfferKind.Subscription));
        var client = Client(feed);

        var india = await GetJson(client, $"/api/availability/items/{RrrId}?country=IN");
        var offers = india.GetProperty("offers").EnumerateArray().ToList();
        Assert.Equal(["Netflix", "Apple TV"], offers.Select(o => o.GetProperty("providerName").GetString()));
        Assert.Equal(["subscription", "rent"], offers.Select(o => o.GetProperty("accessType").GetString()));
        var netflix = offers[0];
        Assert.Equal("tmdb-justwatch", netflix.GetProperty("source").GetString());
        Assert.Equal("/logo8.jpg", netflix.GetProperty("logoPath").GetString());
        Assert.Equal("https://www.themoviedb.org/watch?locale=IN", netflix.GetProperty("deepLink").GetString());
        // Live, no history: no start date is claimed, and no prices are invented.
        Assert.Equal(JsonValueKind.Null, netflix.GetProperty("availableFrom").ValueKind);
        Assert.Equal(JsonValueKind.Null, offers[1].GetProperty("price").ValueKind);

        var us = await GetJson(client, $"/api/availability/items/{RrrId}?country=US");
        Assert.Single(us.GetProperty("offers").EnumerateArray());
    }

    [Fact]
    public async Task A_title_the_feed_doesnt_list_in_a_country_has_no_offers_there()
    {
        var feed = new FakeWatchProviderFeed();
        feed.Listings["movie:579974"] = FakeWatchProviderFeed.Listing(("IN", "8", "Netflix", WatchOfferKind.Subscription));

        var us = await GetJson(Client(feed), $"/api/availability/items/{RrrId}?country=US");
        Assert.Empty(us.GetProperty("offers").EnumerateArray());
    }

    [Fact]
    public async Task Without_a_database_there_are_no_providers_or_changes()
    {
        var client = factory.CreateClient();
        Assert.Empty((await GetJson(client, "/api/availability/providers?country=IN")).EnumerateArray());
        Assert.Empty((await GetJson(client, "/api/availability/changes?country=IN")).GetProperty("items").EnumerateArray());
        // Departures aren't announced by the feed, so "leaving" is never guessed.
        Assert.Empty((await GetJson(client, "/api/availability/changes?country=IN&type=leaving")).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Item_availability_for_unknown_item_is_404()
    {
        var response = await factory.CreateClient().GetAsync($"/api/availability/items/{Guid.Empty}?country=US");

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
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_lists_availability_and_reference_endpoints()
    {
        var paths = (await GetJson(factory.CreateClient(), "/openapi/v1.json")).GetProperty("paths");

        foreach (var path in new[]
                 {
                     "/api/availability/items/{itemId}", "/api/availability/providers", "/api/availability/changes", "/api/markets",
                 })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"{path} is missing from the OpenAPI document.");
        }
    }

    private HttpClient Client(FakeWatchProviderFeed feed) =>
        factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IWatchProviderFeed>(feed))).CreateClient();

    private static async Task<JsonElement> GetJson(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
