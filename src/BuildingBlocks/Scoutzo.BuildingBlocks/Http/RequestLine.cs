using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace Scoutzo.BuildingBlocks.Http;

/// <summary>
/// One short log line per API request: method, the route's pattern, status and time ("api GET /api/catalog/items/{id}
/// 200 41 ms"). The pattern, never the address: no ids, tokens, query strings, users or IPs. Enough to see which
/// request started the API or waited for the serverless database to wake (tens of seconds). Health checks aren't logged.
/// </summary>
public sealed class RequestLineMiddleware(RequestDelegate next, ILogger<RequestLineMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            await next(context);
        }
        finally
        {
            var route = Route(context.GetEndpoint());
            if (route != "/health")
            {
                logger.LogInformation("api {Method} {Route} {Status} {Ms} ms",
                    context.Request.Method, route, context.Response.StatusCode, (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
        }
    }

    /// <summary>The matched route's pattern; "(no route)" for an address nothing answers.</summary>
    public static string Route(Endpoint? endpoint) =>
        endpoint is RouteEndpoint { RoutePattern.RawText: { Length: > 0 } pattern } ? pattern : "(no route)";
}

public static class RequestLineExtensions
{
    public static IApplicationBuilder UseRequestLine(this IApplicationBuilder app) => app.UseMiddleware<RequestLineMiddleware>();
}
