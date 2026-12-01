using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Scoutzo.Api.Tests;

/// <summary>Starting the API must not read the database by itself (the serverless database would never sleep).</summary>
public class ColdStartTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public void The_key_ring_is_not_read_as_the_app_starts()
    {
        var startUp = factory.Services.GetServices<IHostedService>().Select(s => s.GetType().Name);

        Assert.DoesNotContain("DataProtectionHostedService", startUp);
    }
}
