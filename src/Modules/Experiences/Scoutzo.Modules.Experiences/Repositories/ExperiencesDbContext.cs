using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Experiences.BusinessObjects;
using Scoutzo.Modules.Experiences.DataObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Scoutzo.Modules.Experiences.Repositories;

/// <summary>The Experiences module's tables, all in the <c>experiences</c> schema. No other module reads them.</summary>
internal sealed class ExperiencesDbContext(DbContextOptions<ExperiencesDbContext> options) : DbContext(options)
{
    public const string Schema = "experiences";

    public DbSet<Experience> Experiences => Set<Experience>();

    public DbSet<ExperienceTag> Tags => Set<ExperienceTag>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Experience>(e =>
        {
            e.ToTable("Experiences", t =>
            {
                t.HasCheckConstraint("CK_Experiences_Price", "[PriceMin] IS NULL OR [PriceMax] IS NULL OR [PriceMin] <= [PriceMax]");
                t.HasCheckConstraint("CK_Experiences_Currency", "([PriceMin] IS NULL AND [PriceMax] IS NULL) OR [Currency] IS NOT NULL");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Slug).HasMaxLength(80);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Summary).HasMaxLength(300);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Setting).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.CostLevel).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.PriceMin).HasPrecision(12, 2);
            e.Property(x => x.PriceMax).HasPrecision(12, 2);
            e.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.CountryCode).HasMaxLength(2).IsFixedLength();
            e.Property(x => x.LocationName).HasMaxLength(200);
            e.Property(x => x.PlaceSearch).HasMaxLength(80);
            e.Property(x => x.StepsJson).HasMaxLength(1000);
            e.Ignore(x => x.Steps);
            e.Property(x => x.SourceProvider).HasMaxLength(32);
            e.Property(x => x.SourceExternalId).HasMaxLength(128);
            e.Property(x => x.SourceUrl).HasMaxLength(512);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.SourceProvider, x.SourceExternalId }).IsUnique().HasFilter("[SourceExternalId] IS NOT NULL");
            e.HasIndex(x => new { x.IsPublished, x.EditorialRank });
            e.HasIndex(x => x.CountryCode);
            e.HasMany(x => x.Tags).WithOne().HasForeignKey(t => t.ExperienceId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Tags).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.HasData(ExperienceSeedData.ExperienceRows());
        });

        modelBuilder.Entity<ExperienceTag>(e =>
        {
            e.ToTable("ExperienceTags");
            e.HasKey(t => new { t.ExperienceId, t.Vocabulary, t.Code });
            e.Property(t => t.Vocabulary).HasMaxLength(16);
            e.Property(t => t.Code).HasMaxLength(32);
            e.HasIndex(t => new { t.Vocabulary, t.Code });
            e.HasData(ExperienceSeedData.TagRows());
        });
    }
}

/// <summary>Lets <c>dotnet ef</c> build the model without running the host. The connection string is never used.</summary>
internal sealed class ExperiencesDbContextDesignTimeFactory : IDesignTimeDbContextFactory<ExperiencesDbContext>
{
    public ExperiencesDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ExperiencesDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, ExperiencesDbContext.Schema))
            .Options);
}
