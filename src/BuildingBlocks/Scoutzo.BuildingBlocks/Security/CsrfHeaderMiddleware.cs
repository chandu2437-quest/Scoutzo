using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Scoutzo.BuildingBlocks.Security;

/// <summary>
/// CSRF protection for cookie-authenticated APIs: every state-changing <c>/api</c> request must carry
/// <c>X-Scoutzo-Csrf: 1</c>. Browsers cannot add a custom header to a cross-site request without a CORS
/// preflight, and CORS never allows credentials here, so a forged form or fetch from another site is rejected.
/// The auth cookie is also SameSite=Lax. Admin requests (X-Admin-Key) are exempt: that header proves intent.
/// </summary>
public sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Scoutzo-Csrf";

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var unsafeMethod = !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method));
        if (unsafeMethod &&
            request.Path.StartsWithSegments("/api") &&
            !request.Headers.ContainsKey(AdminKeyEndpointFilter.HeaderName) &&
            request.Headers[HeaderName] != "1")
        {
            await Results.Problem(
                    title: "Missing CSRF header",
                    detail: $"State-changing requests must send the header {HeaderName}: 1.",
                    statusCode: StatusCodes.Status403Forbidden)
                .ExecuteAsync(context);
            return;
        }

        await next(context);
    }
}

public static class CsrfHeaderExtensions
{
    public static IApplicationBuilder UseCsrfHeaderCheck(this IApplicationBuilder app) => app.UseMiddleware<CsrfHeaderMiddleware>();
}
