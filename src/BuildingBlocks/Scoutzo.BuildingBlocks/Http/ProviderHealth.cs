using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Scoutzo.BuildingBlocks.Security;

namespace Scoutzo.BuildingBlocks.Http;

/// <summary>How an outside provider has been answering this process, judged from its most recent calls.</summary>
public enum ProviderHealthStatus
{
    /// <summary>No key or settings: the provider is never called.</summary>
    NotConfigured,

    /// <summary>Configured, but not called since this process started.</summary>
    NoCallsYet,

    Healthy,

    /// <summary>Some recent calls failed, or the latest one did.</summary>
    Degraded,

    /// <summary>The latest calls all failed.</summary>
    Down,
}

/// <summary>
/// One provider's record since this process started. Counts and timings only: never a URL, key, query or location.
/// </summary>
/// <param name="Calls">Calls since start; a call that was retried counts once.</param>
/// <param name="RecentCalls">How many of the latest calls the recent figures cover (at most <see cref="ProviderHealthLog.Window"/>).</param>
/// <param name="LastFailureKind">"timeout", "network", "rateLimited", "unauthorized", "serverError" or "cancelledByProvider".</param>
public sealed record ProviderHealthReport(
    string Id,
    string Name,
    ProviderHealthStatus Status,
    long Calls,
    long Failures,
    int RecentCalls,
    int RecentFailures,
    int? MedianMs,
    int? P95Ms,
    DateTimeOffset? LastSuccessAt,
    DateTimeOffset? LastFailureAt,
    string? LastFailureKind);

/// <param name="Since">When this process started counting. Figures are per process and are lost on restart.</param>
public sealed record ProviderHealthResponse(DateTimeOffset Since, IReadOnlyList<ProviderHealthReport> Providers);

/// <summary>The providers whose HTTP clients are tracked, with how to tell whether each is configured.</summary>
public sealed class ProviderHealthOptions
{
    public Dictionary<string, (string Name, Func<IServiceProvider, bool> IsConfigured)> Providers { get; } = new(StringComparer.Ordinal);
}

/// <summary>
/// In-memory record of how each outside provider answers (spec V3: provider health; latency and errors without personal
/// data). One per process: the API and the Worker each keep their own, and a restart starts again.
/// </summary>
public sealed class ProviderHealthLog(TimeProvider time)
{
    /// <summary>The recent figures and the status look at this many latest calls.</summary>
    public const int Window = 50;

    /// <summary>This many failures in a row (and nothing since) mean "down".</summary>
    public const int DownAfter = 3;

    private readonly ConcurrentDictionary<string, Entry> entries = new(StringComparer.Ordinal);

    public DateTimeOffset Since { get; } = time.GetUtcNow();

    public void Record(string providerId, TimeSpan elapsed, string? failureKind)
    {
        var entry = entries.GetOrAdd(providerId, _ => new Entry());
        lock (entry)
        {
            entry.Calls++;
            entry.Recent.Enqueue(((int)Math.Min(int.MaxValue, elapsed.TotalMilliseconds), failureKind is null));
            if (entry.Recent.Count > Window)
            {
                entry.Recent.Dequeue();
            }

            if (failureKind is null)
            {
                entry.LastSuccessAt = time.GetUtcNow();
                entry.FailuresInARow = 0;
            }
            else
            {
                entry.Failures++;
                entry.FailuresInARow++;
                entry.LastFailureAt = time.GetUtcNow();
                entry.LastFailureKind = failureKind;
            }
        }
    }

    public ProviderHealthReport Report(string id, string name, bool configured)
    {
        if (!entries.TryGetValue(id, out var entry))
        {
            return new ProviderHealthReport(id, name, configured ? ProviderHealthStatus.NoCallsYet : ProviderHealthStatus.NotConfigured,
                0, 0, 0, 0, null, null, null, null, null);
        }

        lock (entry)
        {
            var recent = entry.Recent.ToArray();
            var failed = recent.Count(r => !r.Ok);
            var times = recent.Where(r => r.Ok).Select(r => r.Ms).Order().ToArray();
            var status = entry.FailuresInARow >= DownAfter ? ProviderHealthStatus.Down
                : entry.FailuresInARow > 0 || failed * 5 >= recent.Length ? ProviderHealthStatus.Degraded
                : ProviderHealthStatus.Healthy;
            return new ProviderHealthReport(id, name, status, entry.Calls, entry.Failures, recent.Length, failed,
                times.Length == 0 ? null : times[times.Length / 2],
                times.Length == 0 ? null : times[Math.Min(times.Length - 1, (int)Math.Ceiling(times.Length * 0.95) - 1)],
                entry.LastSuccessAt, entry.LastFailureAt, entry.LastFailureKind);
        }
    }

    private sealed class Entry
    {
        public long Calls;
        public long Failures;
        public int FailuresInARow;
        public DateTimeOffset? LastSuccessAt;
        public DateTimeOffset? LastFailureAt;
        public string? LastFailureKind;
        public Queue<(int Ms, bool Ok)> Recent { get; } = new();
    }
}

/// <summary>
/// Times each call to a provider and records whether it answered. Sits outside the retry handler, so a call that
/// succeeded on a retry is one success. A "not found" or "bad request" is the provider answering; timeouts, network
/// errors, 5xx, 429 and rejected keys (401/403) are failures. Logs the provider, kind and time only.
/// </summary>
internal sealed class ProviderHealthHandler(string providerId, ProviderHealthLog log, ILogger<ProviderHealthHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        string? failure;
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            failure = FailureKind(response.StatusCode);
            Finish(started, failure);
            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw; // the caller gave up (the visitor left): says nothing about the provider
        }
        catch (Exception ex)
        {
            failure = ex is OperationCanceledException or TimeoutException || ex.GetType().Name.Contains("Timeout", StringComparison.Ordinal) ? "timeout"
                : ex is HttpRequestException ? "network"
                : "cancelledByProvider";
            Finish(started, failure);
            throw;
        }
    }

    internal static string? FailureKind(HttpStatusCode status) => (int)status switch
    {
        429 => "rateLimited",
        401 or 403 => "unauthorized",
        >= 500 => "serverError",
        _ => null,
    };

    private void Finish(long started, string? failure)
    {
        var elapsed = Stopwatch.GetElapsedTime(started);
        log.Record(providerId, elapsed, failure);
        if (failure is not null)
        {
            logger.LogWarning("Provider {Provider} failed ({Kind}) after {Ms} ms.", providerId, failure, (int)elapsed.TotalMilliseconds);
        }
    }
}

public static class ProviderHealthExtensions
{
    /// <summary>
    /// Records this client's calls under <paramref name="id"/>. Call it before adding the resilience handler, so retries
    /// are inside one recorded call.
    /// </summary>
    public static IHttpClientBuilder TrackProviderHealth(this IHttpClientBuilder builder, string id, string name, Func<IServiceProvider, bool> isConfigured)
    {
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddSingleton<ProviderHealthLog>();
        builder.Services.Configure<ProviderHealthOptions>(o => o.Providers[id] = (name, isConfigured));
        return builder.AddHttpMessageHandler(sp =>
            new ProviderHealthHandler(id, sp.GetRequiredService<ProviderHealthLog>(), sp.GetRequiredService<ILogger<ProviderHealthHandler>>()));
    }

    /// <summary>Maps <c>GET /api/admin/providers/health</c> (admin key).</summary>
    public static IEndpointRouteBuilder MapProviderHealthEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/admin/providers/health", (IServiceProvider services, IOptions<ProviderHealthOptions> options) =>
            {
                // Nothing tracked (no module registered a provider): an empty list, not an error.
                var log = services.GetService<ProviderHealthLog>();
                var providers = log is null
                    ? []
                    : options.Value.Providers.OrderBy(p => p.Value.Name, StringComparer.OrdinalIgnoreCase)
                        .Select(p => log.Report(p.Key, p.Value.Name, p.Value.IsConfigured(services)))
                        .ToList();
                return TypedResults.Ok(new ProviderHealthResponse(log?.Since ?? DateTimeOffset.UtcNow, providers));
            })
            .WithTags("Admin: Providers")
            .WithName("Admin_GetProviderHealth")
            .WithSummary("How each outside provider has been answering this API process since it started.")
            .WithDescription(
                "Per provider: status (notConfigured | noCallsYet | healthy | degraded | down), calls and failures, the median and " +
                "95th-percentile time of the latest successful calls, and when and how it last failed. Counts and timings only. " +
                "In memory per process: a restart or another replica starts from zero, and the Worker keeps its own.")
            .RequireAdminKey();
        return endpoints;
    }
}
