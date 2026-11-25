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

    public DbSet<ExperienceTemplate> Templates => Set<ExperienceTemplate>();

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

        // Experience templates (Dynamic Experience spec §14): versioned recipes with steps, occasions and rules.
        modelBuilder.Entity<ExperienceTemplate>(e =>
        {
            e.ToTable("ExperienceTemplates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Slug).HasMaxLength(80);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Setting).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.IdeaSlug).HasMaxLength(80);
            e.HasIndex(x => new { x.Slug, x.Version }).IsUnique();
            // At most one active version per slug.
            e.HasIndex(x => x.Slug).IsUnique().HasFilter("[Status] = 'Active'").HasDatabaseName("IX_ExperienceTemplates_Slug_Active");
            e.HasMany(x => x.Steps).WithOne().HasForeignKey(s => s.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Occasions).WithOne().HasForeignKey(o => o.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Rules).WithOne().HasForeignKey(r => r.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasData(TemplateSeedData.TemplateRows());
        });

        modelBuilder.Entity<ExperienceTemplateStep>(e =>
        {
            e.ToTable("ExperienceTemplateSteps", t =>
                t.HasCheckConstraint("CK_ExperienceTemplateSteps_Minutes", "[MinMinutes] > 0 AND [MinMinutes] <= [DefaultMinutes] AND [DefaultMinutes] <= [MaxMinutes]"));
            e.HasKey(x => new { x.TemplateId, x.StepKey });
            e.Property(x => x.StepKey).HasMaxLength(32);
            e.Property(x => x.Label).HasMaxLength(60);
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Capability).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.PlaceSearch).HasMaxLength(80);
            e.HasData(TemplateSeedData.StepRows());
        });

        modelBuilder.Entity<ExperienceTemplateOccasion>(e =>
        {
            e.ToTable("ExperienceTemplateOccasions");
            e.HasKey(x => new { x.TemplateId, x.OccasionCode });
            e.Property(x => x.OccasionCode).HasMaxLength(32);
            e.HasIndex(x => new { x.OccasionCode, x.Priority });
            e.HasData(TemplateSeedData.OccasionRows());
        });

        modelBuilder.Entity<ExperienceTemplateRule>(e =>
        {
            e.ToTable("ExperienceTemplateRules", t => t.HasCheckConstraint("CK_ExperienceTemplateRules_Json", "ISJSON([ParametersJson]) = 1"));
            e.HasKey(x => new { x.TemplateId, x.RuleCode });
            e.Property(x => x.RuleCode).HasMaxLength(40);
            e.Property(x => x.ParametersJson).HasMaxLength(500);
            e.HasData(TemplateSeedData.RuleRows());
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
