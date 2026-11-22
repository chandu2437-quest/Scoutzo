using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Endpoints.Dtos;
using Scoutzo.Modules.Plans.Endpoints.Mappings;
using Scoutzo.Modules.Plans.Managers;

namespace Scoutzo.Modules.Plans.Endpoints;

/// <summary>Invitations and RSVP: the organizer's people panel, and guests answering with their personal link.</summary>
internal static class RsvpEndpoints
{
    public static IEndpointRouteBuilder MapRsvpEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/plans/{id:guid}").WithTags("Plans").RequireAuthorization();

        group.MapGet("/people", People)
            .WithName("Plans_People")
            .WithSummary("Guests with their answers, the headcount and the RSVP settings (organizer only).");

        group.MapPost("/invitations", AddInvitation)
            .WithName("Plans_AddInvitation")
            .WithSummary("Invites a guest by name and returns their personal link token (shown once; only its hash is kept).");

        group.MapPost("/invitations/{invitationId:guid}/link", NewLink)
            .WithName("Plans_NewInvitationLink")
            .WithSummary("A new personal link for a guest; their old link stops working.");

        group.MapDelete("/invitations/{invitationId:guid}", RemoveInvitation)
            .WithName("Plans_RemoveInvitation")
            .WithSummary("Removes a guest; their link stops working.");

        group.MapPost("/invitations/{invitationId:guid}/extras", DecideExtras)
            .WithName("Plans_DecideExtras")
            .WithSummary("Approves a guest's extra guests (409 if they don't fit the capacity) or turns the request down.");

        group.MapPut("/rsvp-settings", UpdateSettings)
            .WithName("Plans_UpdateRsvpSettings")
            .WithSummary("Extras on/off, max extras per invite (0-5), capacity (409 below the confirmed count), approval, deadline (local time).");

        // Guests: the personal link is the permission (no account). Never cached or indexed.
        var guest = endpoints.MapGroup("/api/invites").WithTags("Plans").RequireRateLimiting(RateLimitPolicies.Places);

        guest.MapGet("/{token}", GetInvite)
            .WithName("Invites_Get")
            .WithSummary("The plan as the guest sees it, with their own answer. 404 for unknown or revoked links.");

        guest.MapPut("/{token}/rsvp", Respond)
            .WithName("Invites_Respond")
            .WithSummary("The guest's answer: going | maybe | declined, name, extra guests, a note for the organizer. 409 when closed or full.");

        return endpoints;
    }

    private static async Task<Results<Ok<PlanPeopleDto>, NotFound>> People(Guid id, ICurrentUser user, RsvpManager rsvp, CancellationToken ct) =>
        await rsvp.GetPeopleAsync(user.RequiredUserId, id, ct) is { } people ? TypedResults.Ok(people.ToDto()) : TypedResults.NotFound();

    private static async Task<Results<Ok<InvitationLinkDto>, NotFound, ValidationProblem, ProblemHttpResult>> AddInvitation(
        Guid id, AddInvitationRequestDto body, ICurrentUser user, RsvpManager rsvp, CancellationToken ct) =>
        PlansEndpoints.Map(await rsvp.AddAsync(user.RequiredUserId, id, body.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<InvitationLinkDto>, NotFound, ValidationProblem, ProblemHttpResult>> NewLink(
        Guid id, Guid invitationId, ICurrentUser user, RsvpManager rsvp, CancellationToken ct) =>
        PlansEndpoints.Map(await rsvp.LinkAsync(user.RequiredUserId, id, invitationId, ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RemoveInvitation(
        Guid id, Guid invitationId, ICurrentUser user, RsvpManager rsvp, CancellationToken ct) =>
        await rsvp.RemoveAsync(user.RequiredUserId, id, invitationId, ct) switch
        {
            Outcome.Ok => TypedResults.NoContent(),
            Outcome.NotFound => TypedResults.NotFound(),
            _ => TypedResults.Problem("The plan changed while you were editing it. Reload and try again.", statusCode: StatusCodes.Status409Conflict),
        };

    private static async Task<Results<Ok<PlanPeopleDto>, NotFound, ValidationProblem, ProblemHttpResult>> DecideExtras(
        Guid id, Guid invitationId, ExtrasDecisionRequestDto body, ICurrentUser user, RsvpManager rsvp, CancellationToken ct) =>
        PlansEndpoints.Map(await rsvp.DecideExtrasAsync(user.RequiredUserId, id, invitationId, body.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<PlanPeopleDto>, NotFound, ValidationProblem, ProblemHttpResult>> UpdateSettings(
        Guid id, UpdateRsvpSettingsRequestDto body, ICurrentUser user, RsvpManager rsvp, CancellationToken ct) =>
        PlansEndpoints.Map(await rsvp.UpdateSettingsAsync(user.RequiredUserId, id, body.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));

    private static async Task<Results<Ok<InviteViewDto>, NotFound>> GetInvite(string token, RsvpManager rsvp, HttpResponse response, CancellationToken ct)
    {
        NoStore(response);
        return await rsvp.GetInviteAsync(token, ct) is { } invite ? TypedResults.Ok(invite.ToDto()) : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<InviteViewDto>, NotFound, ValidationProblem, ProblemHttpResult>> Respond(
        string token, RespondRequestDto body, RsvpManager rsvp, HttpResponse response, CancellationToken ct)
    {
        NoStore(response);
        return PlansEndpoints.Map(await rsvp.RespondAsync(token, body.ToModel(), ct), v => TypedResults.Ok(v.ToDto()));
    }

    private static void NoStore(HttpResponse response)
    {
        response.Headers.CacheControl = "private, no-store";
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    }
}
