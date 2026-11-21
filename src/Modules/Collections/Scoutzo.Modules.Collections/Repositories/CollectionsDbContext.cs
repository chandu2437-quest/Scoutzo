using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Collections.BusinessObjects;
using Scoutzo.Modules.Collections.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Scoutzo.Modules.Collections.Repositories;

/// <summary>Collections and their items, in the <c>collections</c> schema.</summary>
internal sealed class CollectionsDbContext(DbContextOptions<CollectionsDbContext> options) : DbContext(options)
{
    public const string Schema = "collections";

    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<CollectionItem> Items => Set<CollectionItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Collection>(e =>
        {
            e.ToTable("Collections");
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.Name).HasMaxLength(CollectionRecord.MaxNameLength);
            e.HasIndex(c => new { c.UserId, c.Name }).IsUnique();
            // At most one default collection per user.
            e.HasIndex(c => c.UserId).IsUnique().HasFilter("[IsDefault] = 1").HasDatabaseName("IX_Collections_UserId_Default");
            e.HasMany(c => c.Items).WithOne().HasForeignKey(i => i.CollectionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CollectionItem>(e =>
        {
            e.ToTable("CollectionItems");
            e.HasKey(i => new { i.CollectionId, i.ItemType, i.ItemId });
            e.Property(i => i.ItemType).HasConversion<string>().HasMaxLength(16);
            e.HasIndex(i => new { i.ItemType, i.ItemId });
        });
    }
}

internal sealed class CollectionsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<CollectionsDbContext>
{
    public CollectionsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CollectionsDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, CollectionsDbContext.Schema))
            .Options);
}
