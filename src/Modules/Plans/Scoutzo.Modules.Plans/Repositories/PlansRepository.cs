using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.DataObjects;
using Microsoft.EntityFrameworkCore;

namespace Scoutzo.Modules.Plans.Repositories;

/// <summary>Plans in SQL Server (EF Core), with optimistic concurrency on the plan row.</summary>
internal sealed class PlansRepository(PlansDbContext db) : IPlansRepository
{
    public async Task<IReadOnlyList<PlanRecord>> ListAsync(Guid ownerId, CancellationToken cancellationToken) =>
        [.. (await db.Plans.AsNoTracking().Include(p => p.Items).Where(p => p.OwnerId == ownerId).ToListAsync(cancellationToken)).Select(ToRecord)];

    public Task<int> CountAsync(Guid ownerId, CancellationToken cancellationToken) =>
        db.Plans.CountAsync(p => p.OwnerId == ownerId, cancellationToken);

    public async Task<PlanRecord?> GetAsync(Guid ownerId, Guid id, CancellationToken cancellationToken) =>
        await db.Plans.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == ownerId, cancellationToken) is { } plan
            ? ToRecord(plan)
            : null;

    public async Task<PlanRecord?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Plans.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id, cancellationToken) is { } plan
            ? ToRecord(plan)
            : null;

    public async Task<PlanRecord?> FindByClientDraftIdAsync(Guid ownerId, Guid clientDraftId, CancellationToken cancellationToken) =>
        await db.Plans.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.OwnerId == ownerId && p.ClientDraftId == clientDraftId, cancellationToken) is { } plan
            ? ToRecord(plan)
            : null;

    public async Task<bool> AddAsync(PlanRecord plan, CancellationToken cancellationToken)
    {
        var row = new Plan(plan.Id, plan.OwnerId, plan.Occasion, plan.CreatedAt);
        CopyTo(row, plan);
        db.Plans.Add(row);
        foreach (var item in plan.Items)
        {
            var itemRow = new PlanItem(item.Id, plan.Id, item.ItemType, item.ReferenceId);
            CopyTo(itemRow, item);
            db.Items.Add(itemRow);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (plan.ClientDraftId is not null)
        {
            // The same draft was created by another request a moment ago (unique owner + draft id).
            db.ChangeTracker.Clear();
            return false;
        }

        plan.RowVersion = row.RowVersion;
        return true;
    }

    public async Task<bool> SaveAsync(PlanRecord plan, CancellationToken cancellationToken)
    {
        var row = await db.Plans.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == plan.Id && p.OwnerId == plan.OwnerId, cancellationToken);
        if (row is null)
        {
            return false;
        }

        // Compare against the version the plan was read at, not the one just loaded.
        db.Entry(row).Property(p => p.RowVersion).OriginalValue = plan.RowVersion;
        if (!row.RowVersion.SequenceEqual(plan.RowVersion))
        {
            return false;
        }

        CopyTo(row, plan);
        var wanted = plan.Items.ToDictionary(i => i.Id);
        foreach (var itemRow in row.Items.Where(i => !wanted.ContainsKey(i.Id)).ToList())
        {
            row.Items.Remove(itemRow);
            db.Items.Remove(itemRow);
        }

        foreach (var item in plan.Items)
        {
            var itemRow = row.Items.FirstOrDefault(i => i.Id == item.Id);
            if (itemRow is null)
            {
                itemRow = new PlanItem(item.Id, plan.Id, item.ItemType, item.ReferenceId);
                row.Items.Add(itemRow);
                db.Items.Add(itemRow);
            }

            CopyTo(itemRow, item);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        plan.RowVersion = row.RowVersion;
        return true;
    }

    public async Task<bool> DeleteAsync(Guid ownerId, Guid id, CancellationToken cancellationToken)
    {
        var row = await db.Plans.Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == ownerId, cancellationToken);
        if (row is null)
        {
            return false;
        }

        db.Plans.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static void CopyTo(Plan row, PlanRecord plan)
    {
        row.Title = plan.Title;
        row.Status = plan.Status;
        row.TimeZoneId = plan.TimeZoneId;
        row.StartDate = plan.StartDate;
        row.EndDate = plan.EndDate;
        row.BudgetAmount = plan.BudgetAmount;
        row.Currency = plan.Currency;
        row.Notes = plan.Notes;
        row.StartTime = plan.StartTime;
        row.EndTime = plan.EndTime;
        row.Area = plan.Area;
        row.PartySize = plan.PartySize;
        row.ClientDraftId = plan.ClientDraftId;
        row.GuestsJson = plan.Guests.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(plan.Guests);
        row.UpdatedAt = plan.UpdatedAt;
    }

    private static void CopyTo(PlanItem row, PlanItemRecord item)
    {
        row.Sequence = item.Sequence;
        row.Title = item.Title;
        row.StartsAtLocal = item.StartsAtLocal;
        row.EndsAtLocal = item.EndsAtLocal;
        row.StartsAtUtc = item.StartsAtUtc;
        row.EndsAtUtc = item.EndsAtUtc;
        row.EstimatedCost = item.EstimatedCost;
        row.CostBasis = item.CostBasis == CostBases.PerPerson ? CostBases.PerPerson : null;
        row.Quantity = item.Quantity;
        row.DurationMinutes = item.DurationMinutes;
        row.Notes = item.Notes;
        row.PlaceId = item.PlaceId;
        row.PlaceName = item.PlaceName;
        row.PlaceKind = item.PlaceKind;
        row.StepKind = item.StepKind;
    }

    private static PlanRecord ToRecord(Plan p) => new(
        p.Id, p.OwnerId, p.Title, p.Occasion, p.Status, p.TimeZoneId, p.StartDate, p.EndDate, p.BudgetAmount, p.Currency, p.Notes,
        p.CreatedAt, p.UpdatedAt, p.RowVersion,
        p.Items.Select(i =>
        {
            var item = new PlanItemRecord(i.Id, i.Sequence, i.ItemType, i.ReferenceId, i.Title) {
                EstimatedCost = i.EstimatedCost, Notes = i.Notes, StepKind = i.StepKind,
                CostBasis = i.CostBasis == CostBases.PerPerson ? CostBases.PerPerson : CostBases.Group,
                Quantity = i.Quantity, DurationMinutes = i.DurationMinutes,
            };
            item.Schedule(i.StartsAtLocal, i.StartsAtUtc, i.EndsAtLocal, i.EndsAtUtc);
            item.SetPlace(i.PlaceId, i.PlaceName, i.PlaceKind);
            return item;
        }))
    {
        StartTime = p.StartTime,
        EndTime = p.EndTime,
        Area = p.Area,
        PartySize = p.PartySize,
        ClientDraftId = p.ClientDraftId,
        Guests = p.GuestsJson is null ? [] : System.Text.Json.JsonSerializer.Deserialize<List<string>>(p.GuestsJson) ?? [],
    };

    public async Task<PlanShareRecord?> GetActiveShareAsync(Guid planId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await db.Shares.AsNoTracking()
            .Where(s => s.PlanId == planId && s.RevokedAt == null && (s.ExpiresAt == null || s.ExpiresAt > now))
            .OrderByDescending(s => s.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken) is { } share
            ? ToRecord(share)
            : null;

    public async Task ReplaceShareAsync(PlanShareRecord share, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await RevokeAllAsync(share.PlanId, now, cancellationToken);
        db.Shares.Add(new PlanShare
        {
            Id = share.Id,
            PlanId = share.PlanId,
            TokenHash = share.TokenHash,
            CreatedAt = share.CreatedAt,
            ExpiresAt = share.ExpiresAt,
            ShowCosts = share.ShowCosts,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RevokeSharesAsync(Guid planId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var any = await RevokeAllAsync(planId, now, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return any;
    }

    public async Task<(PlanRecord Plan, PlanShareRecord Share)?> GetSharedAsync(byte[] tokenHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var share = await db.Shares.AsNoTracking()
            .FirstOrDefaultAsync(s => s.TokenHash == tokenHash && s.RevokedAt == null && (s.ExpiresAt == null || s.ExpiresAt > now), cancellationToken);
        if (share is null)
        {
            return null;
        }

        var plan = await db.Plans.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.Id == share.PlanId, cancellationToken);
        return plan is null ? null : (ToRecord(plan), ToRecord(share));
    }

    private async Task<bool> RevokeAllAsync(Guid planId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = await db.Shares.Where(s => s.PlanId == planId && s.RevokedAt == null).ToListAsync(cancellationToken);
        foreach (var share in active)
        {
            share.RevokedAt = now;
        }

        return active.Count > 0;
    }

    private static PlanShareRecord ToRecord(PlanShare s) => new(s.Id, s.PlanId, s.TokenHash, s.CreatedAt, s.ExpiresAt, s.RevokedAt, s.ShowCosts);
}
