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

    public async Task AddAsync(PlanRecord plan, CancellationToken cancellationToken)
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

        await db.SaveChangesAsync(cancellationToken);
        plan.RowVersion = row.RowVersion;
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
        row.ShareToken = plan.ShareToken;
        row.StartTime = plan.StartTime;
        row.EndTime = plan.EndTime;
        row.Area = plan.Area;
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
        row.Notes = item.Notes;
        row.PlaceId = item.PlaceId;
        row.PlaceName = item.PlaceName;
        row.PlaceKind = item.PlaceKind;
    }

    private static PlanRecord ToRecord(Plan p) => new(
        p.Id, p.OwnerId, p.Title, p.Occasion, p.Status, p.TimeZoneId, p.StartDate, p.EndDate, p.BudgetAmount, p.Currency, p.Notes,
        p.CreatedAt, p.UpdatedAt, p.RowVersion,
        p.Items.Select(i =>
        {
            var item = new PlanItemRecord(i.Id, i.Sequence, i.ItemType, i.ReferenceId, i.Title) { EstimatedCost = i.EstimatedCost, Notes = i.Notes };
            item.Schedule(i.StartsAtLocal, i.StartsAtUtc, i.EndsAtLocal, i.EndsAtUtc);
            item.SetPlace(i.PlaceId, i.PlaceName, i.PlaceKind);
            return item;
        }))
    {
        ShareToken = p.ShareToken,
        StartTime = p.StartTime,
        EndTime = p.EndTime,
        Area = p.Area,
        Guests = p.GuestsJson is null ? [] : System.Text.Json.JsonSerializer.Deserialize<List<string>>(p.GuestsJson) ?? [],
    };

    public async Task<PlanRecord?> GetSharedAsync(string token, CancellationToken cancellationToken) =>
        await db.Plans.AsNoTracking().Include(p => p.Items).FirstOrDefaultAsync(p => p.ShareToken == token, cancellationToken) is { } plan
            ? ToRecord(plan)
            : null;
}
