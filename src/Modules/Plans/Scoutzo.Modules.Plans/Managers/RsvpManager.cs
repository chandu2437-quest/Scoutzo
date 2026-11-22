using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Repositories;

namespace Scoutzo.Modules.Plans.Managers;

/// <summary>
/// Invitations and RSVP (spec v4 §23–24): the organizer's people panel, personal invite links and guests' answers.
/// Answers and approvals are saved against the RSVP settings' version, so two guests can't both take the last spot.
/// </summary>
internal sealed class RsvpManager(IRsvpRepository rsvp, IPlansRepository plans, PlansManager views, TimeProvider time)
{
    private const int MaxCapacity = 1000;
    private const int Attempts = 3;

    // ---- Organizer ----

    public async Task<PlanPeople?> GetPeopleAsync(Guid userId, Guid planId, CancellationToken ct)
    {
        var plan = await plans.GetAsync(userId, planId, ct);
        if (plan is null)
        {
            return null;
        }

        await rsvp.SyncNamesAsync(planId, plan.Guests, time.GetUtcNow(), ct);
        return People(await rsvp.ListAsync(planId, ct), await rsvp.GetSettingsAsync(planId, ct) ?? new RsvpSettingsRecord());
    }

    /// <summary>Adds a guest and makes their personal link (returned once).</summary>
    public async Task<Result<InvitationLink>> AddAsync(Guid userId, Guid planId, AddInvitationRequest request, CancellationToken ct)
    {
        var plan = await plans.GetAsync(userId, planId, ct);
        if (plan is null)
        {
            return Result<InvitationLink>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        var name = request.Name?.Trim() ?? "";
        if (name.Length is 0 or > PlanRecord.MaxGuestNameLength || name.Any(char.IsControl))
        {
            return Fail<InvitationLink>("name", $"Give the guest a name of up to {PlanRecord.MaxGuestNameLength} characters.");
        }

        if (plan.Guests.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            return Fail<InvitationLink>("name", $"{name} is already invited.");
        }

        if (plan.Guests.Count >= Limits.MaxGuests)
        {
            return Fail<InvitationLink>("name", $"Up to {Limits.MaxGuests} guests.");
        }

        plan.Guests.Add(name);
        plan.Touch(time.GetUtcNow());
        if (!await plans.SaveAsync(plan, ct))
        {
            return Result<InvitationLink>.Fail(Outcome.Conflict, "plan", "The plan changed while you were editing it. Reload and try again.");
        }

        await rsvp.SyncNamesAsync(planId, plan.Guests, time.GetUtcNow(), ct);
        var invitation = (await rsvp.ListAsync(planId, ct)).First(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
        return Result<InvitationLink>.Ok(await NewLinkAsync(invitation, ct));
    }

    /// <summary>A new personal link for a guest; their old link stops working.</summary>
    public async Task<Result<InvitationLink>> LinkAsync(Guid userId, Guid planId, Guid invitationId, CancellationToken ct)
    {
        if (await GetPeopleAsync(userId, planId, ct) is null)
        {
            return Result<InvitationLink>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        var invitation = (await rsvp.ListAsync(planId, ct)).FirstOrDefault(i => i.Id == invitationId);
        return invitation is null
            ? Result<InvitationLink>.Fail(Outcome.NotFound, "id", "Guest not found.")
            : Result<InvitationLink>.Ok(await NewLinkAsync(invitation, ct));
    }

    /// <summary>Removes a guest from the plan; their link stops working.</summary>
    public async Task<Outcome> RemoveAsync(Guid userId, Guid planId, Guid invitationId, CancellationToken ct)
    {
        var plan = await plans.GetAsync(userId, planId, ct);
        if (plan is null)
        {
            return Outcome.NotFound;
        }

        await rsvp.SyncNamesAsync(planId, plan.Guests, time.GetUtcNow(), ct);
        var invitation = (await rsvp.ListAsync(planId, ct)).FirstOrDefault(i => i.Id == invitationId);
        if (invitation is null)
        {
            return Outcome.NotFound;
        }

        plan.Guests.RemoveAll(g => string.Equals(g, invitation.Name, StringComparison.OrdinalIgnoreCase));
        plan.Touch(time.GetUtcNow());
        if (!await plans.SaveAsync(plan, ct))
        {
            return Outcome.Conflict;
        }

        await rsvp.SyncNamesAsync(planId, plan.Guests, time.GetUtcNow(), ct);
        return Outcome.Ok;
    }

    public async Task<Result<PlanPeople>> UpdateSettingsAsync(Guid userId, Guid planId, UpdateRsvpSettingsRequest request, CancellationToken ct)
    {
        var plan = await plans.GetAsync(userId, planId, ct);
        if (plan is null)
        {
            return Result<PlanPeople>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var settings = await rsvp.GetSettingsAsync(planId, ct) ?? new RsvpSettingsRecord();
            var invitations = await rsvp.ListAsync(planId, ct);
            if (request.MaxExtras is { } maxExtras)
            {
                if (maxExtras is < 0 or > InvitationRecord.MaxExtras)
                {
                    return Fail<PlanPeople>("maxExtras", $"Extra guests per invite must be between 0 and {InvitationRecord.MaxExtras}.");
                }

                settings.MaxExtras = maxExtras;
            }

            settings.AllowExtras = request.AllowExtras ?? settings.AllowExtras;
            settings.RequireApproval = request.RequireApproval ?? settings.RequireApproval;
            if (request.ClearCapacity == true)
            {
                settings.Capacity = null;
            }
            else if (request.Capacity is { } capacity)
            {
                if (capacity is < 1 or > MaxCapacity)
                {
                    return Fail<PlanPeople>("capacity", $"Capacity must be between 1 and {MaxCapacity}.");
                }

                // Never evict anyone silently: the organizer resolves it first.
                var confirmed = Count(invitations, settings).Confirmed;
                if (capacity < confirmed)
                {
                    return Fail<PlanPeople>("capacity", $"{confirmed} people are already confirmed (you included). Set at least {confirmed}, or change answers first.");
                }

                settings.Capacity = capacity;
            }

            if (request.ClearDeadline == true)
            {
                settings.DeadlineLocal = null;
                settings.DeadlineUtc = null;
            }
            else if (request.Deadline is { } local)
            {
                var zone = PlanTime.FindZone(plan.TimeZoneId) ?? TimeZoneInfo.Utc;
                var (utc, error) = PlanTime.ToUtc(PlanTime.Trim(local), zone);
                if (error is not null)
                {
                    return Fail<PlanPeople>("deadline", error);
                }

                settings.DeadlineLocal = PlanTime.Trim(local);
                settings.DeadlineUtc = utc;
            }

            if (await rsvp.SaveAsync(planId, settings, [], ct))
            {
                return Result<PlanPeople>.Ok(People(await rsvp.ListAsync(planId, ct), await rsvp.GetSettingsAsync(planId, ct) ?? settings));
            }
        }

        return Result<PlanPeople>.Fail(Outcome.Conflict, "plan", "Answers are coming in right now. Try again.");
    }

    /// <summary>Approves a guest's requested extras (if they fit) or turns the request down.</summary>
    public async Task<Result<PlanPeople>> DecideExtrasAsync(Guid userId, Guid planId, Guid invitationId, ExtrasDecisionRequest request, CancellationToken ct)
    {
        if (await plans.GetAsync(userId, planId, ct) is null)
        {
            return Result<PlanPeople>.Fail(Outcome.NotFound, "id", "Plan not found.");
        }

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var settings = await rsvp.GetSettingsAsync(planId, ct) ?? new RsvpSettingsRecord();
            var invitations = await rsvp.ListAsync(planId, ct);
            var invitation = invitations.FirstOrDefault(i => i.Id == invitationId);
            if (invitation is null)
            {
                return Result<PlanPeople>.Fail(Outcome.NotFound, "id", "Guest not found.");
            }

            if (request.Approve == true)
            {
                invitation.ExtrasApproved = invitation.ExtrasRequested;
                if (CapacityError(invitations, settings, invitation) is { } full)
                {
                    return Result<PlanPeople>.Fail(Outcome.Conflict, "capacity", full);
                }
            }
            else
            {
                invitation.ExtrasRequested = invitation.ExtrasApproved;
            }

            if (await rsvp.SaveAsync(planId, settings, [invitation], ct))
            {
                return Result<PlanPeople>.Ok(People(await rsvp.ListAsync(planId, ct), await rsvp.GetSettingsAsync(planId, ct) ?? settings));
            }
        }

        return Result<PlanPeople>.Fail(Outcome.Conflict, "plan", "Answers are coming in right now. Try again.");
    }

    // ---- Guest (personal link, no account) ----

    public async Task<InviteView?> GetInviteAsync(string token, CancellationToken ct)
    {
        if (await FindAsync(token, ct) is not var (invitation, plan))
        {
            return null;
        }

        var settings = await rsvp.GetSettingsAsync(plan.Id, ct) ?? new RsvpSettingsRecord();
        var invitations = await rsvp.ListAsync(plan.Id, ct);
        var count = Count(invitations, settings);
        var view = await views.PublicViewAsync(plan, showCosts: false, expiresAt: null, ct);
        return new InviteView(view, invitation.Name, invitation.Status, invitation.ResponseName, invitation.ExtrasRequested, invitation.ExtrasApproved,
            invitation.Note, settings.AllowExtras && settings.MaxExtras > 0, settings.AllowExtras ? settings.MaxExtras : 0, settings.RequireApproval,
            settings.DeadlineLocal, Closed(settings), count.SpotsLeft, count.Going, count.Maybe);
    }

    /// <summary>A guest's answer. 409 when answers are closed or the plan is full.</summary>
    public async Task<Result<InviteView>> RespondAsync(string token, RespondRequest request, CancellationToken ct)
    {
        var status = request.Status?.Trim().ToLowerInvariant();
        if (status is not (RsvpStatus.Going or RsvpStatus.Maybe or RsvpStatus.Declined))
        {
            return Fail<InviteView>("status", "Answer going, maybe or declined.");
        }

        var name = request.Name?.Trim();
        if (name is not null && (name.Length is 0 or > InvitationRecord.MaxResponseNameLength || name.Any(char.IsControl)))
        {
            return Fail<InviteView>("name", $"Your name can be 1 to {InvitationRecord.MaxResponseNameLength} characters.");
        }

        if (request.Note?.Length > InvitationRecord.MaxNoteLength)
        {
            return Fail<InviteView>("note", $"The note can be at most {InvitationRecord.MaxNoteLength} characters.");
        }

        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await FindAsync(token, ct) is not var (found, plan))
            {
                return Result<InviteView>.Fail(Outcome.NotFound, "token", "This invite is no longer available.");
            }

            var settings = await rsvp.GetSettingsAsync(plan.Id, ct) ?? new RsvpSettingsRecord();
            if (Closed(settings))
            {
                return Result<InviteView>.Fail(Outcome.Conflict, "deadline", $"Answers closed on {settings.DeadlineLocal:d MMM, h:mm tt}. Contact the organizer.");
            }

            var allowed = settings.AllowExtras ? settings.MaxExtras : 0;
            var extras = request.Extras ?? 0;
            if (extras < 0 || extras > allowed)
            {
                return Fail<InviteView>("extras", allowed == 0 ? "Extra guests aren't part of this invite." : $"You can bring up to {allowed} extra {(allowed == 1 ? "guest" : "guests")}.");
            }

            var invitations = await rsvp.ListAsync(plan.Id, ct);
            var invitation = invitations.First(i => i.Id == found.Id);
            invitation.Status = status;
            invitation.ResponseName = name ?? invitation.ResponseName;
            invitation.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
            invitation.RespondedAt = time.GetUtcNow();
            switch (status)
            {
                case RsvpStatus.Declined:
                    invitation.ExtrasRequested = 0;
                    invitation.ExtrasApproved = 0;
                    break;
                case RsvpStatus.Maybe:
                    invitation.ExtrasRequested = extras;
                    invitation.ExtrasApproved = 0;
                    break;
                default:
                    invitation.ExtrasRequested = extras;
                    invitation.ExtrasApproved = settings.RequireApproval ? Math.Min(invitation.ExtrasApproved, extras) : extras;
                    break;
            }

            if (status == RsvpStatus.Going && CapacityError(invitations, settings, invitation) is { } full)
            {
                return Result<InviteView>.Fail(Outcome.Conflict, "capacity", full);
            }

            if (await rsvp.SaveAsync(plan.Id, settings, [invitation], ct))
            {
                return Result<InviteView>.Ok((await GetInviteAsync(token, ct))!);
            }
        }

        return Result<InviteView>.Fail(Outcome.Conflict, "plan", "Lots of answers at once. Try again.");
    }

    // ---- Helpers ----

    internal static Headcount Count(IReadOnlyList<InvitationRecord> invitations, RsvpSettingsRecord settings)
    {
        var going = invitations.Where(i => i.Status == RsvpStatus.Going).ToList();
        var confirmed = 1 + going.Count + going.Sum(i => i.ExtrasApproved);
        return new Headcount(
            confirmed,
            going.Count,
            invitations.Count(i => i.Status == RsvpStatus.Maybe),
            invitations.Count(i => i.Status == RsvpStatus.Declined),
            invitations.Count(i => i.Status == RsvpStatus.Pending),
            going.Sum(i => i.ExtrasRequested - i.ExtrasApproved),
            settings.Capacity,
            settings.Capacity is { } capacity ? Math.Max(0, capacity - confirmed) : null);
    }

    /// <summary>Null when the confirmed count fits the capacity (or there is none); otherwise what's left for this guest's party.</summary>
    private static string? CapacityError(IReadOnlyList<InvitationRecord> invitations, RsvpSettingsRecord settings, InvitationRecord changed)
    {
        if (settings.Capacity is not { } capacity)
        {
            return null;
        }

        var confirmed = Count(invitations, settings).Confirmed;
        if (confirmed <= capacity)
        {
            return null;
        }

        var others = confirmed - (changed.Status == RsvpStatus.Going ? 1 + changed.ExtrasApproved : 0);
        var left = capacity - others;
        return left <= 0 ? "Sorry, this plan is full." : $"Only {left} {(left == 1 ? "spot is" : "spots are")} left. Bring fewer extra guests.";
    }

    private bool Closed(RsvpSettingsRecord settings) => settings.DeadlineUtc is { } deadline && time.GetUtcNow() >= deadline;

    private static PlanPeople People(List<InvitationRecord> invitations, RsvpSettingsRecord settings) => new(
        new RsvpSettingsView(settings.AllowExtras, settings.MaxExtras, settings.Capacity, settings.RequireApproval, settings.DeadlineLocal),
        Count(invitations, settings),
        [.. invitations.Select(View)]);

    private static InvitationView View(InvitationRecord i) =>
        new(i.Id, i.Name, i.Status, i.ResponseName, i.ExtrasRequested, i.ExtrasApproved, i.Note, i.RespondedAt, i.TokenHash is not null);

    private async Task<InvitationLink> NewLinkAsync(InvitationRecord invitation, CancellationToken ct)
    {
        var token = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        await rsvp.SetLinkAsync(invitation.Id, HashToken(token), ct);
        invitation.TokenHash = HashToken(token);
        return new InvitationLink(View(invitation), token);
    }

    private async Task<(InvitationRecord Invitation, PlanRecord Plan)?> FindAsync(string token, CancellationToken ct)
    {
        if (token.Length != PlanRecord.ShareTokenLength || token.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
        {
            return null;
        }

        var invitation = await rsvp.FindByTokenAsync(HashToken(token), ct);
        var plan = invitation is null ? null : await plans.GetByIdAsync(invitation.PlanId, ct);
        return invitation is null || plan is null ? null : (invitation, plan);
    }

    private static byte[] HashToken(string token) =>
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(token));

    private static Result<T> Fail<T>(string field, string error) => Result<T>.Fail(Outcome.Invalid, field, error);
}
