using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Catalog.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BingeRadar.Modules.Catalog.Infrastructure;

/// <summary>The Catalog module's tables, all in the <c>catalog</c> schema. No other module reads them.</summary>
internal sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string Schema = "catalog";

    public DbSet<CatalogItem> Items => Set<CatalogItem>();
    public DbSet<ContentKind> ContentKinds => Set<ContentKind>();
    public DbSet<Vocabulary> Vocabularies => Set<Vocabulary>();
    public DbSet<TaxonomyTerm> TaxonomyTerms => Set<TaxonomyTerm>();
    public DbSet<ItemTerm> ItemTerms => Set<ItemTerm>();
    public DbSet<ExternalId> ExternalIds => Set<ExternalId>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<ContentKind>(e =>
        {
            e.ToTable("ContentKinds");
            e.HasKey(k => k.Code);
            e.Property(k => k.Code).HasMaxLength(32);
            e.Property(k => k.DisplayName).HasMaxLength(64);
            e.HasData(CatalogSeedData.Kinds);
        });

        modelBuilder.Entity<Vocabulary>(e =>
        {
            e.ToTable("Vocabularies");
            e.HasKey(v => v.Code);
            e.Property(v => v.Code).HasMaxLength(32);
            e.Property(v => v.DisplayName).HasMaxLength(64);
            e.Property(v => v.Description).HasMaxLength(256);
            e.HasData(CatalogSeedData.Vocabularies);
        });

        modelBuilder.Entity<TaxonomyTerm>(e =>
        {
            e.ToTable("TaxonomyTerms");
            e.HasKey(t => t.Id);
            e.Property(t => t.VocabularyCode).HasMaxLength(32);
            e.Property(t => t.Code).HasMaxLength(64);
            e.Property(t => t.DisplayName).HasMaxLength(128);
            e.HasIndex(t => new { t.VocabularyCode, t.Code }).IsUnique();
            e.HasOne<Vocabulary>().WithMany().HasForeignKey(t => t.VocabularyCode).OnDelete(DeleteBehavior.Restrict);
            e.HasData(CatalogSeedData.Terms());
        });

        modelBuilder.Entity<CatalogItem>(e =>
        {
            e.ToTable("Items", t => t.HasCheckConstraint(
                "CK_Items_AttributesJson_IsJson", "[AttributesJson] IS NULL OR ISJSON([AttributesJson]) = 1"));
            e.HasKey(i => i.Id);
            e.Property(i => i.Id).ValueGeneratedNever();
            e.Property(i => i.KindCode).HasMaxLength(32);
            e.Property(i => i.Title).HasMaxLength(512);
            e.Property(i => i.OriginalTitle).HasMaxLength(512);
            e.Property(i => i.OriginalLanguage).HasMaxLength(8);
            e.Property(i => i.PosterPath).HasMaxLength(256);
            e.Property(i => i.BackdropPath).HasMaxLength(256);
            e.HasOne<ContentKind>().WithMany().HasForeignKey(i => i.KindCode).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(i => i.Terms).WithOne().HasForeignKey(t => t.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(i => i.ExternalIds).WithOne().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(i => i.Popularity);
            e.HasIndex(i => i.ReleaseDate);
            e.HasIndex(i => new { i.OriginalLanguage, i.ReleaseYear });
            e.HasIndex(i => i.Title);
        });

        modelBuilder.Entity<ItemTerm>(e =>
        {
            e.ToTable("ItemTerms");
            e.HasKey(t => new { t.ItemId, t.TermId, t.Source });
            e.Property(t => t.Source).HasConversion<string>().HasMaxLength(16);
            e.HasOne(t => t.Term).WithMany().HasForeignKey(t => t.TermId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(t => t.TermId);
        });

        modelBuilder.Entity<ExternalId>(e =>
        {
            e.ToTable("ExternalIds");
            e.HasKey(x => new { x.Source, x.Value });
            e.Property(x => x.Source).HasMaxLength(32);
            e.Property(x => x.Value).HasMaxLength(64);
            e.HasIndex(x => new { x.ItemId, x.Source }).IsUnique();
        });
    }
}

/// <summary>Lets <c>dotnet ef</c> build the model without running the host. The connection string is never used.</summary>
internal sealed class CatalogDbContextDesignTimeFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CatalogDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, CatalogDbContext.Schema))
            .Options);
}
