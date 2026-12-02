using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Api.Tests;

/// <summary>The API logs one line per request with the route's pattern, never the address that was asked for.</summary>
public class RequestLineTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public async Task A_request_is_logged_by_its_route_pattern_without_ids_or_query_strings()
    {
        var lines = new Lines();
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<ILoggerProvider>(lines))).CreateClient();
        var id = Guid.NewGuid();

        await client.GetAsync($"/api/catalog/items/{id}?secret=token-123");
        await client.GetAsync("/api/markets");
        await client.GetAsync("/health");
        await client.GetAsync("/wp-admin/setup.php");

        var logged = lines.All.Where(l => l.StartsWith("api ", StringComparison.Ordinal)).ToList();
        Assert.Contains(logged, l => l.StartsWith("api GET /api/catalog/items/{id", StringComparison.Ordinal) && l.Contains(" 404 "));
        Assert.Contains(logged, l => l.StartsWith("api GET /api/markets 200 ", StringComparison.Ordinal));
        Assert.Contains(logged, l => l.StartsWith("api GET (no route) 404 ", StringComparison.Ordinal));
        Assert.DoesNotContain(logged, l => l.Contains("/health"));
        Assert.DoesNotContain(logged, l => l.Contains(id.ToString()) || l.Contains("token-123") || l.Contains("wp-admin"));
    }

    private sealed class Lines : ILoggerProvider, ILogger
    {
        private readonly List<string> lines = [];

        public IReadOnlyList<string> All
        {
            get
            {
                lock (lines)
                {
                    return [.. lines];
                }
            }
        }

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (lines)
            {
                lines.Add(formatter(state, exception));
            }
        }

        public void Dispose()
        {
        }
    }
}
