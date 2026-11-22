using Microsoft.EntityFrameworkCore;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.DataObjects;

namespace Scoutzo.Modules.Plans.Repositories;

internal sealed class RsvpRepository(PlansDbContext db) : IRsvpRepository
{
    public async Task<List<InvitationRecord>> ListAsync(Guid planId, CancellationToken cancellationToken) =>
        [.. (await db.Invitations.AsNoTracking().Where(i => i.PlanId == planId).OrderBy(i => i.CreatedAt).ToListAsync(cancellationToken)).Select(ToRecord)];

    public async Task<RsvpSettingsRecord?> GetSettingsAsync(Guid planId, CancellationToken cancellationToken) =>
        await db.RsvpSettings.AsNoTracking().FirstOrDefaultAsync(s => s.PlanId == planId, cancellationToken) is { } s
            ? new RsvpSettingsRecord
            {
                AllowExtras = s.AllowExtras,
                MaxExtras = s.MaxExtras,
                Capacity = s.Capacity,
                RequireApproval = s.RequireApproval,
                DeadlineUtc = s.DeadlineUtc,
                DeadlineLocal = s.DeadlineLocal,
                Version = s.Version,
            }
            : null;

    public async Task<InvitationRecord?> FindByTokenAsync(byte[] tokenHash, CancellationToken cancellationToken) =>
        await db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.TokenHash == tokenHash, cancellationToken) is { } row ? ToRecord(row) : null;

    public async Task SyncNamesAsync(Guid planId, IReadOnlyList<string> names, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await db.Invitations.Where(i => i.PlanId == planId).ToListAsync(cancellationToken);
        var wanted = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        db.Invitations.RemoveRange(rows.Where(r => !wanted.Contains(r.Name)));
        var have = new HashSet<string>(rows.Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
        var at = now;
        foreach (var name in names.Where(n => !have.Contains(n)))
        {
            at = at.AddTicks(1); // keeps the list's order
            db.Invitations.Add(new PlanInvitation { Id = Guid.CreateVersion7(at), PlanId = planId, Name = name, CreatedAt = at });
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task SetLinkAsync(Guid invitationId, byte[] tokenHash, CancellationToken cancellationToken)
    {
        var row = await db.Invitations.FirstAsync(i => i.Id == invitationId, cancellationToken);
        row.TokenHash = tokenHash;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> SaveAsync(Guid planId, RsvpSettingsRecord settings, IReadOnlyList<InvitationRecord> changed, CancellationToken cancellationToken)
    {
        var row = await db.RsvpSettings.FirstOrDefaultAsync(s => s.PlanId == planId, cancellationToken);
        if (row is null)
        {
            if (settings.Version.Length > 0)
            {
                return false;
            }

            row = new PlanRsvpSettings { PlanId = planId };
            db.RsvpSettings.Add(row);
        }
        else
        {
            if (!row.Version.SequenceEqual(settings.Version))
            {
                return false;
            }

            db.Entry(row).Property(s => s.Version).OriginalValue = settings.Version;
        }

        row.AllowExtras = settings.AllowExtras;
        row.MaxExtras = settings.MaxExtras;
        row.Capacity = settings.Capacity;
        row.RequireApproval = settings.RequireApproval;
        row.DeadlineUtc = settings.DeadlineUtc;
        row.DeadlineLocal = settings.DeadlineLocal;
        row.Revision++;

        foreach (var invitation in changed)
        {
            var target = await db.Invitations.FirstOrDefaultAsync(i => i.Id == invitation.Id && i.PlanId == planId, cancellationToken);
            if (target is null)
            {
                continue;
            }

            target.Status = invitation.Status;
            target.ResponseName = invitation.ResponseName;
            target.ExtrasRequested = invitation.ExtrasRequested;
            target.ExtrasApproved = invitation.ExtrasApproved;
            target.Note = invitation.Note;
            target.RespondedAt = invitation.RespondedAt;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Concurrency conflict, or two first-time saves racing to create the settings row.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private static InvitationRecord ToRecord(PlanInvitation i) => new()
    {
        Id = i.Id,
        PlanId = i.PlanId,
        Name = i.Name,
        TokenHash = i.TokenHash,
        CreatedAt = i.CreatedAt,
        Status = i.Status,
        ResponseName = i.ResponseName,
        ExtrasRequested = i.ExtrasRequested,
        ExtrasApproved = i.ExtrasApproved,
        Note = i.Note,
        RespondedAt = i.RespondedAt,
    };
}
