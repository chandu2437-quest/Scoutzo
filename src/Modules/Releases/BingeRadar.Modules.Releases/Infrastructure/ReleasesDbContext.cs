using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Releases.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BingeRadar.Modules.Releases.Infrastructure;

/// <summary>The Releases module's tables, in the <c>releases</c> schema.</summary>
internal sealed class ReleasesDbContext(DbContextOptions<ReleasesDbContext> options) : DbContext(options)
{
    public const string Schema = "releases";

    public DbSet<ReleaseEvent> ReleaseEvents => Set<ReleaseEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<ReleaseEvent>(e =>
        {
            e.ToTable("ReleaseEvents");
            e.HasKey(r => r.Id);
            e.Property(r => r.Id).ValueGeneratedNever();
            e.Property(r => r.Country).HasMaxLength(2).IsFixedLength();
            e.Property(r => r.Channel).HasConversion<string>().HasMaxLength(16);
            e.Property(r => r.Note).HasMaxLength(256);
            e.Property(r => r.Source).HasMaxLength(32);
            e.HasIndex(r => new { r.Country, r.Channel, r.ReleaseDate });
            e.HasIndex(r => new { r.ItemId, r.Source });
        });
    }
}

/// <summary>Lets <c>dotnet ef</c> build the model without running the host.</summary>
internal sealed class ReleasesDbContextDesignTimeFactory : IDesignTimeDbContextFactory<ReleasesDbContext>
{
    public ReleasesDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ReleasesDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, ReleasesDbContext.Schema))
            .Options);
}
