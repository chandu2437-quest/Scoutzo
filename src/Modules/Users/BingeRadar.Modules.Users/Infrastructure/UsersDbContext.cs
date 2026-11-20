using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Users.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BingeRadar.Modules.Users.Infrastructure;

/// <summary>ASP.NET Core Identity tables, in the <c>users</c> schema.</summary>
internal sealed class UsersDbContext(DbContextOptions<UsersDbContext> options)
    : IdentityDbContext<QuestUser, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "users";

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.Entity<QuestUser>(e =>
        {
            e.Property(u => u.DisplayName).HasMaxLength(64);
            e.Property(u => u.Country).HasMaxLength(2).IsFixedLength();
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
