using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Users.Domain;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Scoutzo.Modules.Users.Infrastructure;

/// <summary>
/// ASP.NET Core Identity tables, in the <c>users</c> schema, plus the Data Protection key ring that signs the auth cookie
/// and email-link tokens (kept here so they survive restarts and work across replicas).
/// </summary>
internal sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityDbContext<ScoutzoUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public const string Schema = "users";

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.Entity<ScoutzoUser>(e =>
        {
            e.Property(u => u.DisplayName).HasMaxLength(64);
            e.Property(u => u.Country).HasMaxLength(2).IsFixedLength();
        });
        builder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys");
    }
}

internal sealed class UsersDbContextDesignTimeFactory : IDesignTimeDbContextFactory<UsersDbContext>
{
    public UsersDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<UsersDbContext>()
            .UseSqlServer("Server=design-time-only", sql => ModuleDatabase.ConfigureSqlServer(sql, UsersDbContext.Schema))
            .Options);
}
