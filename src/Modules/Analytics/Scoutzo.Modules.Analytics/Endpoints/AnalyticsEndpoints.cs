using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Analytics.Endpoints.Dtos;
using Scoutzo.Modules.Analytics.Endpoints.Mappings;
using Scoutzo.Modules.Analytics.Managers;

namespace Scoutzo.Modules.Analytics.Endpoints;

internal static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/analytics/events", Record)
            .WithTags("Analytics")
            .WithName("Analytics_RecordEvent")
            .WithSummary("Records one anonymous usage event: a funnel step or a click on a link out.")
            .WithDescription("Every value comes from a fixed list; an unknown one is a 400. No user, address, id, search text or " +
                             "position is accepted or kept: the event is counted in memory and written as one log line. " +
                             "Accepted and ignored while the Analytics.Events flag is off.");

        endpoints.MapGet("/api/admin/analytics/summary", Summary)
            .WithTags("Admin: Analytics")
            .WithName("Admin_GetUsageSummary")
            .WithSummary("How often each usage event happened since this API process started.")
            .WithDescription("Counts per event, screen, link kind, provider and country, most frequent first. In memory per process: a " +
                             "restart or another replica starts from zero; the log lines (\"usage …\") are the lasting record.")
            .RequireAdminKey();
        return endpoints;
    }

    private static async Task<Results<Accepted, ValidationProblem>> Record(UsageEventDto request, UsageManager usage)
    {
        var model = request.ToModel();
        var errors = usage.Validate(model);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        await usage.RecordAsync(model);
        return TypedResults.Accepted((string?)null);
    }

    private static Ok<UsageSummaryDto> Summary(UsageManager usage) => TypedResults.Ok(usage.Summary().ToDto());
}
