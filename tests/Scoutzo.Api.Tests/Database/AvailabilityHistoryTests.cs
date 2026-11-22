using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Scoutzo.Api.Tests.Database;

/// <summary>With a database: offers are stored with history, refreshed at most daily, and arrivals become "new" changes.</summary>
[Collection(SqlServerCollection.Name)]
public class AvailabilityHistoryTests(SqlServerFixture db)
{
    [Fact]
    public async Task First_check_has_no_start_dates_later_arrivals_do_and_departures_are_dropped()
    {
        var feed = new FakeWatchProviderFeed();
        var clock = new MovableTime(new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero));
        feed.Listings["movie:579974"] = FakeWatchProviderFeed.Listing(
            ("IN", "8", "Netflix", WatchOfferKind.Subscription),
            ("IN", "2", "Apple TV", WatchOfferKind.Rent));
        using var app = db.Factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IWatchProviderFeed>(feed);
            s.AddSingleton<TimeProvider>(clock);
        }));
        var client = app.CreateClient();
        var url = $"/api/availability/items/{db.TitleId}?country=IN";

        // First check: already there when we started tracking, so no "since" date and not "new".
        var first = await client.GetFromJsonAsync<JsonElement>(url);
        Assert.All(first.GetProperty("offers").EnumerateArray(), o => Assert.Equal(JsonValueKind.Null, o.GetProperty("availableFrom").ValueKind));
        Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/availability/changes?country=IN&since=2026-10-01")).GetProperty("items").EnumerateArray());

        // Within a day: served from the database, no new feed call.
        clock.Now = clock.Now.AddHours(5);
        await client.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(1, feed.Calls);

        // Two days later: Prime Video arrived, Apple TV left.
        clock.Now = new DateTimeOffset(2026, 11, 3, 9, 0, 0, TimeSpan.Zero);
        feed.Listings["movie:579974"] = FakeWatchProviderFeed.Listing(
            ("IN", "8", "Netflix", WatchOfferKind.Subscription),
            ("IN", "119", "Prime Video", WatchOfferKind.Subscription));
        var later = (await client.GetFromJsonAsync<JsonElement>(url)).GetProperty("offers").EnumerateArray().ToList();
        Assert.Equal(2, feed.Calls);
        Assert.Equal(["Netflix", "Prime Video"], later.Select(o => o.GetProperty("providerName").GetString()).Order());
        var prime = later.Single(o => o.GetProperty("providerName").GetString() == "Prime Video");
        Assert.Equal("2026-11-03", prime.GetProperty("availableFrom").GetString());
        Assert.Equal("firstObserved", prime.GetProperty("availableFromKind").GetString());

        var added = (await client.GetFromJsonAsync<JsonElement>("/api/availability/changes?country=IN&since=2026-10-01")).GetProperty("items").EnumerateArray().ToList();
        var change = Assert.Single(added);
        Assert.Equal("Prime Video", change.GetProperty("providerName").GetString());
        Assert.Equal("RRR", change.GetProperty("title").GetString());

        var providers = (await client.GetFromJsonAsync<JsonElement>("/api/availability/providers?country=IN")).EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Netflix", "Prime Video"], providers);
    }
}
