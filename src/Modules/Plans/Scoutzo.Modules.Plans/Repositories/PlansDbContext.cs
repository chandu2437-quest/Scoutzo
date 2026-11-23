using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Plans.BusinessObjects;
using Scoutzo.Modules.Plans.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Scoutzo.Modules.Plans.Repositories;

/// <summary>Plans and their items, in the <c>plans</c> schema. No other module reads them.</summary>
internal sealed class PlansDbContext(DbContextOptions<PlansDbContext> options) : DbContext(options)
{
    public const string Schema = "plans";

    public DbSet<Plan> Plans => Set<Plan>();

    public DbSet<PlanItem> Items => Set<PlanItem>();

    public DbSet<PlanShare> Shares => Set<PlanShare>();

    public DbSet<PlanInvitation> Invitations => Set<PlanInvitation>();

    public DbSet<PlanRsvpSettings> RsvpSettings => Set<PlanRsvpSettings>();

    public DbSet<PlanReminder> Reminders => Set<PlanReminder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Plan>(e =>
        {
            e.ToTable("Plans", t =>
            {
                t.HasCheckConstraint("CK_Plans_Dates", "[StartDate] IS NULL OR [EndDate] IS NULL OR [StartDate] <= [EndDate]");
                t.HasCheckConstraint("CK_Plans_Budget", "[BudgetAmount] IS NULL OR [BudgetAmount] >= 0");
            });
            e.HasKey(p => p.Id);
            e.Property(p => p.Id).ValueGeneratedNever();
            e.Property(p => p.Title).HasMaxLength(PlanRecord.MaxTitleLength);
            e.Property(p => p.Occasion).HasMaxLength(32);
            e.Property(p => p.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(p => p.TimeZoneId).HasMaxLength(64);
            e.Property(p => p.BudgetAmount).HasPrecision(12, 2);
            e.Property(p => p.Currency).HasMaxLength(3).IsFixedLength();
            e.Property(p => p.Notes).HasMaxLength(PlanRecord.MaxNotesLength);
            e.Property(p => p.ShareToken).HasMaxLength(PlanRecord.ShareTokenLength).IsUnicode(false);
            e.Property(p => p.Area).HasMaxLength(PlanRecord.MaxAreaLength);
            e.Property(p => p.PartySize).HasDefaultValue(1);
            e.Property(p => p.GuestsJson).HasMaxLength(2000);
            e.HasIndex(p => p.ShareToken).IsUnique().HasFilter("[ShareToken] IS NOT NULL");
            e.HasIndex(p => new { p.OwnerId, p.ClientDraftId }).IsUnique().HasFilter("[ClientDraftId] IS NOT NULL");
            e.Property(p => p.RowVersion).IsRowVersion();
            e.HasIndex(p => new { p.OwnerId, p.Status, p.StartDate });
            // The reminder Worker: scheduled plans by date.
            e.HasIndex(p => new { p.Status, p.StartDate });
            e.HasMany(p => p.Items).WithOne().HasForeignKey(i => i.PlanId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(p => p.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PlanShare>(e =>
        {
            e.ToTable("PlanShares");
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).ValueGeneratedNever();
            e.Property(s => s.TokenHash).HasMaxLength(32).IsFixedLength();
            e.HasIndex(s => s.TokenHash).IsUnique();
            e.HasIndex(s => s.PlanId);
            e.HasOne<Plan>().WithMany().HasForeignKey(s => s.PlanId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlanReminder>(e =>
        {
            e.ToTable("PlanReminders", t =>
            {
                t.HasCheckConstraint("CK_PlanReminders_Lead", "[LeadMinutes] IN (120, 1440)");
                t.HasCheckConstraint("CK_PlanReminders_Channel", "[Channel] = 'email'");
                t.HasCheckConstraint("CK_PlanReminders_Attempts", "[Attempts] >= 0");
            });
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).ValueGeneratedNever();
            e.Property(r => r.Channel).HasMaxLength(16).IsUnicode(false);
            e.Property(r => r.LastError).HasMaxLength(200);
            e.HasIndex(r => new { r.PlanId, r.LeadMinutes, r.Channel }).IsUnique();
            e.HasOne<Plan>().WithMany().HasForeignKey(r => r.PlanId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlanInvitation>(e =>
        {
            e.ToTable("PlanInvitations", t =>
            {
                t.HasCheckConstraint("CK_PlanInvitations_Extras", "[ExtrasRequested] >= 0 AND [ExtrasApproved] >= 0 AND [ExtrasApproved] <= [ExtrasRequested]");
            });
            e.HasKey(i => i.Id);
            e.Property(i => i.Id).ValueGeneratedNever();
            e.Property(i => i.Name).HasMaxLength(PlanRecord.MaxGuestNameLength);
            e.Property(i => i.TokenHash).HasMaxLength(32).IsFixedLength();
            e.HasIndex(i => i.TokenHash).IsUnique().HasFilter("[TokenHash] IS NOT NULL");
            e.HasIndex(i => i.PlanId);
            e.Property(i => i.Status).HasMaxLength(16).IsUnicode(false);
            e.Property(i => i.ResponseName).HasMaxLength(80);
            e.Property(i => i.Note).HasMaxLength(500);
            e.HasOne<Plan>().WithMany().HasForeignKey(i => i.PlanId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlanRsvpSettings>(e =>
        {
            e.ToTable("PlanRsvpSettings", t =>
            {
                t.HasCheckConstraint("CK_PlanRsvpSettings_Limits", "[MaxExtras] BETWEEN 0 AND 5 AND ([Capacity] IS NULL OR [Capacity] >= 1)");
            });
            e.HasKey(s => s.PlanId);
            e.Property(s => s.DeadlineLocal).HasColumnType("datetime2(0)");
            e.Property(s => s.Version).IsRowVersion();
            e.HasOne<Plan>().WithOne().HasForeignKey<PlanRsvpSettings>(s => s.PlanId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlanItem>(e =>
        {
            e.ToTable("PlanItems", t =>
            {
                t.HasCheckConstraint("CK_PlanItems_Reference", "([ItemType] = 'Custom') OR [ReferenceId] IS NOT NULL");
                t.HasCheckConstraint("CK_PlanItems_Cost", "[EstimatedCost] IS NULL OR [EstimatedCost] >= 0");
                t.HasCheckConstraint("CK_PlanItems_CostBasis", "[CostBasis] IS NULL OR [CostBasis] = 'perPerson'");
                t.HasCheckConstraint("CK_PlanItems_Quantity", "[Quantity] IS NULL OR ([Quantity] >= 1 AND [Quantity] <= 100)");
                t.HasCheckConstraint("CK_PlanItems_Duration", "[DurationMinutes] IS NULL OR ([DurationMinutes] >= 1 AND [DurationMinutes] <= 1440)");
            });
            e.HasKey(i => i.Id);
            e.Property(i => i.Id).ValueGeneratedNever();
            e.Property(i => i.ItemType).HasConversion<string>().HasMaxLength(16);
            e.Property(i => i.Title).HasMaxLength(PlanRecord.MaxTitleLength);
            e.Property(i => i.StartsAtLocal).HasColumnType("datetime2(0)");
            e.Property(i => i.EndsAtLocal).HasColumnType("datetime2(0)");
            e.Property(i => i.EstimatedCost).HasPrecision(12, 2);
            e.Property(i => i.Notes).HasMaxLength(PlanRecord.MaxNotesLength);
            e.Property(i => i.PlaceId).HasMaxLength(PlanRecord.MaxPlaceIdLength).IsUnicode(false);
            e.Property(i => i.PlaceName).HasMaxLength(PlanRecord.MaxTitleLength);
            e.Property(i => i.PlaceKind).HasMaxLength(16).IsUnicode(false);
            e.Property(i => i.StepKind).HasMaxLength(16).IsUnicode(false);
            e.Property(i => i.CostBasis).HasMaxLength(16).IsUnicode(false);
            // Not unique: reorders rewrite every sequence in one transaction.
            e.HasIndex(i => new { i.PlanId, i.Sequence });
            // For reminders (Sprint 4): upcoming items by instant.
            e.HasIndex(i => i.StartsAtUtc);
        });
    }
}

/// <summary>Lets <c>dotnet ef</c> build the model without running the host. The connection string is never used.</summary>
internal sealed class PlansDbContextDesignTimeFactory : IDesignTimeDbContextFactory<PlansDbContext>
{
    public PlansDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PlansDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, PlansDbContext.Schema))
            .Options);
}
