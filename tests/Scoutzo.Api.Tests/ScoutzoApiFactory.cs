using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Scoutzo.Api.Tests;

/// <summary>
/// The API host for endpoint tests: always on the in-memory sample data and never calling TMDB, even when
/// the developer's user-secrets configure a real database, TMDB token or Google Places key.
/// </summary>
public sealed class ScoutzoApiFactory : WebApplicationFactory<Program>
{
    public const string AdminKey = "test-admin-key";

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Scoutzo"] = "",
            ["Tmdb:ReadAccessToken"] = "",
            ["GooglePlaces:ApiKey"] = "",
            ["MovieGlu:Client"] = "",
            ["FeatureManagement:LiveData.movieglu"] = "false",
            ["Here:ApiKey"] = "",
            ["WeatherApi:ApiKey"] = "",
            // Every Air Scraper request is billed against a small monthly allowance: tests must never reach it.
            ["AirScraper:ApiKey"] = "",
            ["FeatureManagement:LiveData.airscraper"] = "false",
            ["ZeptoMail:ApiKey"] = "",
            ["Admin:ApiKey"] = AdminKey,
        }));
}
