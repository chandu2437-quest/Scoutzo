using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Users.DataObjects;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Scoutzo.Modules.Users.Repositories;

/// <summary>
/// ASP.NET Core Identity tables, in the <c>users</c> schema, plus the Data Protection key ring that signs the auth cookie
/// and email-link tokens (kept here so they survive restarts and work across replicas).
/// </summary>
internal sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityDbContext<ScoutzoUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public const string Schema = "users";

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public DbSet<UserPreferences> Preferences => Set<UserPreferences>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.Entity<ScoutzoUser>(e =>
        {
            e.Property(u => u.DisplayName).HasMaxLength(64);
            e.Property(u => u.FirstName).HasMaxLength(50);
            e.Property(u => u.LastName).HasMaxLength(50);
            e.Property(u => u.Country).HasMaxLength(2).IsFixedLength();
        });
        builder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys");
        builder.Entity<UserPreferences>(e =>
        {
            e.ToTable("Preferences");
            e.HasKey(p => p.UserId);
            e.HasOne<ScoutzoUser>().WithOne().HasForeignKey<UserPreferences>(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            // Short code lists, stored as JSON arrays.
            e.PrimitiveCollection(p => p.Interests).HasMaxLength(1000);
            e.PrimitiveCollection(p => p.Cuisines).HasMaxLength(1000);
            e.PrimitiveCollection(p => p.MovieGenres).HasMaxLength(1000);
            e.PrimitiveCollection(p => p.MovieLanguages).HasMaxLength(200);
        });
    }
}

internal sealed class UsersDbContextDesignTimeFactory : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<UsersDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, UsersDbContext.Schema))
            .Options);
}
