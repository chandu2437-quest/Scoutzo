using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using NetTopologySuite.Geometries;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.DataObjects;

namespace Scoutzo.Modules.Travel.Repositories;

/// <summary>The Travel module's tables, all in the <c>travel</c> schema. No other module reads them.</summary>
internal sealed class TravelDbContext(DbContextOptions<TravelDbContext> options) : DbContext(options)
{
    public const string Schema = "travel";

    /// <summary>WGS 84, the coordinate system of GPS and of SQL Server's <c>geography</c> type.</summary>
    public const int Srid = 4326;

    public DbSet<DestinationRow> Destinations => Set<DestinationRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<DestinationRow>(e =>
        {
            e.ToTable("Destinations", t => t.HasCheckConstraint("CK_Destinations_Nights", "[MinNights] >= 0 AND [MinNights] <= [MaxNights]"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Slug).HasMaxLength(80);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Region).HasMaxLength(80);
            e.Property(x => x.CountryCode).HasMaxLength(2).IsFixedLength();
            e.Property(x => x.Location).HasColumnType("geography");
            e.Property(x => x.Styles).HasMaxLength(120);
            e.Property(x => x.BestMonths).HasMaxLength(40);
            e.Property(x => x.Summary).HasMaxLength(300);
            e.Property(x => x.AirportCode).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.AirportName).HasMaxLength(120);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.CountryCode, x.IsPublished });
            e.HasData(DestinationSeedData.Destinations.Select(ToRow));
        });
    }

    /// <summary>Longitude is X and latitude is Y: the order SQL Server and NetTopologySuite expect.</summary>
    public static Point PointAt(double latitude, double longitude) => new(longitude, latitude) { SRID = Srid };

    private static DestinationRow ToRow(Destination d) => new()
    {
        Id = d.Id,
        Slug = d.Slug,
        Name = d.Name,
        Region = d.Region,
        CountryCode = d.CountryCode,
        Location = PointAt(d.Latitude, d.Longitude),
        Styles = string.Join(',', d.Styles),
        MinNights = d.MinNights,
        MaxNights = d.MaxNights,
        BestMonths = string.Join(',', d.BestMonths),
        Summary = d.Summary,
        AirportCode = d.Airport?.Code,
        AirportName = d.Airport?.Name,
        AirportKm = d.Airport?.Km,
        IsPublished = true,
    };
}

/// <summary>Lets <c>dotnet ef</c> build the model without running the host. The connection string is never used.</summary>
internal sealed class TravelDbContextDesignTimeFactory : IDesignTimeDbContextFactory<TravelDbContext>
{
    public TravelDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<TravelDbContext>()
            .UseSqlServer("Server=design-time-only", sql =>
            {
                ModuleDatabase.ConfigureSqlServer(sql, TravelDbContext.Schema);
                sql.UseNetTopologySuite();
            })
            .Options);
}
