using Scoutzo.Modules.Plans.BusinessObjects;

namespace Scoutzo.Modules.Plans.Repositories;

/// <summary>Invitations and RSVP settings (schema plans). Callers check plan ownership first.</summary>
internal interface IRsvpRepository
{
    Task<List<InvitationRecord>> ListAsync(Guid planId, CancellationToken cancellationToken);

    Task<RsvpSettingsRecord?> GetSettingsAsync(Guid planId, CancellationToken cancellationToken);

    /// <summary>The invitation behind a personal link, or null.</summary>
    Task<InvitationRecord?> FindByTokenAsync(byte[] tokenHash, CancellationToken cancellationToken);

    /// <summary>Makes the invitations match the plan's guest names: adds missing ones, removes ones no longer listed.</summary>
    Task SyncNamesAsync(Guid planId, IReadOnlyList<string> names, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Stores a new personal link hash for an invitation (the old link stops working).</summary>
    Task SetLinkAsync(Guid invitationId, byte[] tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the settings and changed invitations together, only if the settings are still at <c>settings.Version</c>
    /// (empty = not created yet). False when someone else saved in between: reload and check again.
    /// </summary>
    Task<bool> SaveAsync(Guid planId, RsvpSettingsRecord settings, IReadOnlyList<InvitationRecord> changed, CancellationToken cancellationToken);
}
