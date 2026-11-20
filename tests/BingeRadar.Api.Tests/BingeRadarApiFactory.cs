using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace BingeRadar.Api.Tests;

/// <summary>
/// The API host for endpoint tests: always on the in-memory sample data and never calling TMDB, even when
/// the developer's user-secrets configure a real database, TMDB token or Google Places key.
/// </summary>
public sealed class BingeRadarApiFactory : WebApplicationFactory<Program>
{
    public const string AdminKey = "test-admin-key";

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:BingeRadar"] = "",
            ["Tmdb:ReadAccessToken"] = "",
            ["GooglePlaces:ApiKey"] = "",
            ["Admin:ApiKey"] = AdminKey,
        }));
}
