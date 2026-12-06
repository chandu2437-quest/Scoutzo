using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Scoutzo.Modules.Ingestion.Contracts;
using Scoutzo.Modules.Ingestion.ExternalServices.LiveData;
using Scoutzo.Modules.Ingestion.Managers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Scoutzo.Api.Tests;

/// <summary>The live-data registry (provider spec v1.1 §5): nothing is supported until a licensed provider is switched on.</summary>
public class LiveDataTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public async Task Without_providers_every_capability_is_reported_unsupported()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/discovery/live-data?country=in");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("IN", body.GetProperty("country").GetString());
        var capabilities = body.GetProperty("capabilities").EnumerateArray().ToList();
        Assert.Equal(["eventSearch", "showtimes", "bookingLinks", "priceRanges", "routes", "weather", "flightFares", "hotelPrices"], capabilities.Select(c => c.GetProperty("capability").GetString()));
        Assert.All(capabilities, c =>
        {
            Assert.False(c.GetProperty("supported").GetBoolean());
            Assert.Equal(JsonValueKind.Null, c.GetProperty("providerName").ValueKind);
        });

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/discovery/live-data?country=FR")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/discovery/live-data")).StatusCode);
    }

    [Fact]
    public async Task A_provider_counts_only_when_configured_licensed_for_the_country_and_flagged_on()
    {
        var events = new Source("ticketmaster", "Ticketmaster", configured: true, LiveDataCapability.EventSearch, LiveDataCapability.PriceRanges);
        var showtimesA = new Source("showtimes-a", "Showtimes A", configured: true, LiveDataCapability.Showtimes, LiveDataCapability.BookingLinks);
        var showtimesB = new Source("showtimes-b", "Showtimes B", configured: true, LiveDataCapability.Showtimes);
        var noKey = new Source("no-key", "No key", configured: false, LiveDataCapability.EventSearch);
        var registry = Registry(new Dictionary<string, string?>
        {
            ["LiveData:Providers:ticketmaster:Countries:0"] = "US",
            ["FeatureManagement:LiveData.ticketmaster"] = "true",
            ["LiveData:Providers:showtimes-a:Countries:0"] = "US",
            ["LiveData:Providers:showtimes-a:Countries:1"] = "IN",
            ["LiveData:Providers:showtimes-a:Priority"] = "20",
            ["FeatureManagement:LiveData.showtimes-a"] = "true",
            ["LiveData:Providers:showtimes-b:Countries:0"] = "IN",
            ["LiveData:Providers:showtimes-b:Priority"] = "10",
            ["FeatureManagement:LiveData.showtimes-b"] = "false",
            ["LiveData:Providers:no-key:Countries:0"] = "IN",
            ["FeatureManagement:LiveData.no-key"] = "true",
        }, events, showtimesA, showtimesB, noKey);

        var us = (await registry.GetCoverageAsync("us", CancellationToken.None)).Capabilities.ToDictionary(c => c.Capability);
        Assert.Equal("Ticketmaster", us[LiveDataCapability.EventSearch].ProviderName);
        Assert.Equal("Ticketmaster", us[LiveDataCapability.PriceRanges].ProviderName);
        Assert.Equal("Showtimes A", us[LiveDataCapability.Showtimes].ProviderName);

        // India: Ticketmaster isn't licensed there; B has the better priority but its flag is off; no-key has no credentials.
        var india = (await registry.GetCoverageAsync("IN", CancellationToken.None)).Capabilities.ToDictionary(c => c.Capability);
        Assert.False(india[LiveDataCapability.EventSearch].Supported);
        Assert.False(india[LiveDataCapability.PriceRanges].Supported);
        Assert.Equal("Showtimes A", india[LiveDataCapability.Showtimes].ProviderName);
        Assert.Same(showtimesA, await registry.ResolveAsync("IN", LiveDataCapability.BookingLinks));
    }

    [Fact]
    public async Task Among_usable_providers_the_lower_priority_number_wins()
    {
        var a = new Source("a", "A", configured: true, LiveDataCapability.Showtimes);
        var b = new Source("b", "B", configured: true, LiveDataCapability.Showtimes);
        var registry = Registry(new Dictionary<string, string?>
        {
            ["LiveData:Providers:a:Countries:0"] = "IN",
            ["LiveData:Providers:a:Priority"] = "50",
            ["FeatureManagement:LiveData.a"] = "true",
            ["LiveData:Providers:b:Countries:0"] = "IN",
            ["LiveData:Providers:b:Priority"] = "5",
            ["FeatureManagement:LiveData.b"] = "true",
        }, a, b);

        Assert.Same(b, await registry.ResolveAsync("IN", LiveDataCapability.Showtimes));
        Assert.Null(await registry.ResolveAsync("US", LiveDataCapability.Showtimes));
    }

    private static LiveDataRegistry Registry(Dictionary<string, string?> settings, params ILiveDataSource[] sources)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddFeatureManagement();
        services.AddOptions<LiveDataOptions>().Bind(configuration.GetSection(LiveDataOptions.Section));
        foreach (var source in sources)
        {
            services.AddSingleton(source);
        }

        services.AddScoped<LiveDataRegistry>();
        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<LiveDataRegistry>();
    }

    private sealed class Source(string id, string name, bool configured, params LiveDataCapability[] capabilities) : ILiveDataSource
    {
        public string Id => id;
        public string Name => name;
        public string? Attribution => null;
        public IReadOnlySet<LiveDataCapability> Capabilities { get; } = capabilities.ToHashSet();
        public bool IsConfiguredFor(string country) => configured;
    }
}
