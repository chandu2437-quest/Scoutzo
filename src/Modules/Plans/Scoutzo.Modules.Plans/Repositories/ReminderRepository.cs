using Microsoft.EntityFrameworkCore;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.Contracts;
using Scoutzo.Modules.Plans.DataObjects;

namespace Scoutzo.Modules.Plans.Repositories;

internal sealed class ReminderRepository(PlansDbContext db) : IReminderRepository
{
    public async Task<List<ReminderRecord>> ListForPlanAsync(Guid planId, CancellationToken cancellationToken) =>
        [.. (await db.Reminders.AsNoTracking().Where(r => r.PlanId == planId).ToListAsync(cancellationToken)).Select(ToRecord)];

    public async Task SetForPlanAsync(Guid planId, Guid ownerId, IReadOnlyCollection<int> leadMinutes, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var rows = await db.Reminders.Where(r => r.PlanId == planId).ToListAsync(cancellationToken);
        db.Reminders.RemoveRange(rows.Where(r => !leadMinutes.Contains(r.LeadMinutes)));
        foreach (var lead in leadMinutes.Where(l => rows.All(r => r.LeadMinutes != l)))
        {
            db.Reminders.Add(new PlanReminder
            {
                Id = Guid.CreateVersion7(now),
                PlanId = planId,
                OwnerId = ownerId,
                LeadMinutes = lead,
                Channel = ReminderLeads.Email,
                CreatedAt = now,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<ReminderRecord>> ListCandidatesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        [.. (await db.Reminders.AsNoTracking()
            .Where(r => db.Plans.Any(p => p.Id == r.PlanId && p.Status == PlanStatus.Scheduled && p.StartDate >= from && p.StartDate <= to))
            .ToListAsync(cancellationToken)).Select(ToRecord)];

    public async Task<bool> TryClaimAsync(Guid id, DateTimeOffset now, DateTimeOffset leaseUntil, CancellationToken cancellationToken) =>
        await db.Reminders
            .Where(r => r.Id == id && (r.LeaseUntil == null || r.LeaseUntil < now))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.LeaseUntil, leaseUntil), cancellationToken) == 1;

    public async Task SaveDeliveryAsync(ReminderRecord reminder, CancellationToken cancellationToken) =>
        await db.Reminders
            .Where(r => r.Id == reminder.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.SentForStartUtc, reminder.SentForStartUtc)
                .SetProperty(r => r.SentAt, reminder.SentAt)
                .SetProperty(r => r.AttemptStartUtc, reminder.AttemptStartUtc)
                .SetProperty(r => r.Attempts, reminder.Attempts)
                .SetProperty(r => r.NextAttemptAt, reminder.NextAttemptAt)
                .SetProperty(r => r.GaveUpForStartUtc, reminder.GaveUpForStartUtc)
                .SetProperty(r => r.LastError, reminder.LastError)
                .SetProperty(r => r.LeaseUntil, (DateTimeOffset?)null), cancellationToken);

    private static ReminderRecord ToRecord(PlanReminder r) => new()
    {
        Id = r.Id,
        PlanId = r.PlanId,
        OwnerId = r.OwnerId,
        LeadMinutes = r.LeadMinutes,
        Channel = r.Channel,
        SentForStartUtc = r.SentForStartUtc,
        SentAt = r.SentAt,
        AttemptStartUtc = r.AttemptStartUtc,
        Attempts = r.Attempts,
        NextAttemptAt = r.NextAttemptAt,
        GaveUpForStartUtc = r.GaveUpForStartUtc,
        LastError = r.LastError,
    };
}
