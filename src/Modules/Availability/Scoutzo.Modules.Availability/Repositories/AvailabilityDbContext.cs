using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Availability.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Scoutzo.Modules.Availability.Repositories;

/// <summary>The Availability module's tables, in the <c>availability</c> schema.</summary>
internal sealed class AvailabilityDbContext(DbContextOptions<AvailabilityDbContext> options) : DbContext(options)
{
    public const string Schema = "availability";

    public DbSet<AvailabilityOffer> Offers => Set<AvailabilityOffer>();
    public DbSet<AvailabilityCheck> Checks => Set<AvailabilityCheck>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<AvailabilityOffer>(e =>
        {
            e.ToTable("Offers");
            e.HasKey(o => o.Id);
            e.Property(o => o.Id).ValueGeneratedNever();
            e.Property(o => o.Country).HasMaxLength(2).IsFixedLength();
            e.Property(o => o.ProviderId).HasMaxLength(32);
            e.Property(o => o.ProviderName).HasMaxLength(128);
            e.Property(o => o.LogoPath).HasMaxLength(256);
            e.Property(o => o.AccessType).HasConversion<string>().HasMaxLength(16);
            e.Property(o => o.Link).HasMaxLength(512);
            e.Property(o => o.Source).HasMaxLength(32);
            e.HasIndex(o => new { o.ItemId, o.Country, o.ProviderId, o.AccessType, o.Source }).IsUnique();
            e.HasIndex(o => new { o.Country, o.FirstObservedAt });
        });
        modelBuilder.Entity<AvailabilityCheck>(e =>
        {
            e.ToTable("Checks");
            e.HasKey(c => new { c.ItemId, c.Source });
            e.Property(c => c.Source).HasMaxLength(32);
        });
    }
}

/// <summary>Lets <c>dotnet ef</c> build the model without running the host.</summary>
internal sealed class AvailabilityDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AvailabilityDbContext>
{
    public AvailabilityDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<AvailabilityDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, AvailabilityDbContext.Schema))
            .Options);
}
