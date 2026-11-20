using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace BingeRadar.BuildingBlocks.Security;

/// <summary>
/// Protects admin endpoints with the <c>X-Admin-Key</c> header, compared against config <c>Admin:ApiKey</c>.
/// No key configured → 403 for everyone (admin is off). Missing or wrong key → 401.
/// </summary>
public sealed class AdminKeyEndpointFilter(IConfiguration configuration) : IEndpointFilter
{
    public const string HeaderName = "X-Admin-Key";
    public const string ConfigKey = "Admin:ApiKey";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var expected = configuration[ConfigKey];
        if (string.IsNullOrEmpty(expected))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Admin endpoints are disabled",
                detail: $"Set {ConfigKey} (user-secrets or environment) to enable them.");
        }

        var provided = context.HttpContext.Request.Headers[HeaderName].ToString();
        if (!FixedTimeEquals(provided, expected))
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Missing or invalid admin key",
                detail: $"Send the admin key in the {HeaderName} header.");
        }

        return await next(context);
    }

    private static bool FixedTimeEquals(string provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
}

public static class AdminEndpointExtensions
{
    /// <summary>Requires the admin key on every endpoint in the group and documents the header in OpenAPI.</summary>
    public static TBuilder RequireAdminKey<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder
    {
        builder.AddEndpointFilter<TBuilder, AdminKeyEndpointFilter>();
        builder.AddOpenApiOperationTransformer((operation, _, _) =>
        {
            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = AdminKeyEndpointFilter.HeaderName,
                In = ParameterLocation.Header,
                Required = true,
                Description = "Admin API key (config Admin:ApiKey).",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
            operation.Responses ??= [];
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing or invalid admin key" });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Admin endpoints are disabled" });
            return Task.CompletedTask;
        });
        return builder;
    }

    /// <summary>Current user from the request, and rate limits (see <see cref="RateLimitPolicies"/>).</summary>
    public static IServiceCollection AddBingeRadarSecurity(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // Sign-in, registration and password endpoints: per client IP, to slow down password guessing.
            // The limit is read per request (config RateLimits:AuthPerMinute, default 10) so hosts and tests can change it.
            options.AddPolicy(RateLimitPolicies.Auth, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimits:AuthPerMinute", 10),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
            // Paid external lookups (e.g. Google Places searches and photos): a cost guard. Config RateLimits:PlacesPerMinute, default 300
            // (the web app's server makes these calls, so the partition is effectively per web server).
            options.AddPolicy(RateLimitPolicies.Places, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue("RateLimits:PlacesPerMinute", 300),
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                }));
        });
        return services;
    }
}

public static class RateLimitPolicies
{
    /// <summary>Config RateLimits:AuthPerMinute (default 10) requests per minute per IP. For authentication endpoints.</summary>
    public const string Auth = "auth";

    /// <summary>Config RateLimits:PlacesPerMinute (default 300) per IP. For endpoints that call a paid places provider.</summary>
    public const string Places = "places";
}
