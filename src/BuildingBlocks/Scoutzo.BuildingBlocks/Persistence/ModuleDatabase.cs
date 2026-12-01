using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Scoutzo.BuildingBlocks.Persistence;

/// <summary>
/// One SQL Server database, one schema per module. The connection string <c>ConnectionStrings:Scoutzo</c>
/// lives in user-secrets (local) or environment variables / Key Vault (deployed), never in git.
/// </summary>
/// <remarks>
/// When no connection string is configured, modules fall back to their in-memory sample data so the API
/// and its tests still run without a database. Configuration is read at resolve time, not registration
/// time, so test hosts can override it.
/// </remarks>
public static class ModuleDatabase
{
    public const string ConnectionStringName = "Scoutzo";

    /// <summary>Config key that turns on applying migrations at startup (on in appsettings.Development.json).</summary>
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>How long a "this build is migrated" note stands before the database is checked again anyway.</summary>
    private static readonly TimeSpan MigrationNoteValidFor = TimeSpan.FromDays(30);

    public static bool IsConfigured(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration.GetConnectionString(ConnectionStringName));

    /// <summary>Registers a module's DbContext against the shared database, keeping its migrations history in its own schema.</summary>
    /// <param name="configureSqlServer">Extra provider settings a module needs (Travel: spatial types).</param>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, string schema,
        Action<Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder>? configureSqlServer = null)
        where TContext : DbContext
    {
        services.AddDbContext<TContext>((sp, options) =>
        {
            var connectionString = sp.GetRequiredService<IConfiguration>().GetConnectionString(ConnectionStringName);
            options.UseSqlServer(connectionString, sql =>
            {
                ConfigureSqlServer(sql, schema);
                configureSqlServer?.Invoke(sql);
            });
        });
        return services;
    }

    /// <summary>Shared SQL Server settings, also used by each module's design-time factory (dotnet ef).</summary>
    public static void ConfigureSqlServer(
        Microsoft.EntityFrameworkCore.Infrastructure.SqlServerDbContextOptionsBuilder sql, string schema)
    {
        sql.MigrationsHistoryTable("__EFMigrationsHistory", schema);
        sql.EnableRetryOnFailure();
    }

    /// <summary>
    /// Applies pending migrations for one module when a database is configured and migrate-on-startup is on: once per
    /// build where a durable cache is configured (see the note below), otherwise on every start.
    /// </summary>
    public static async Task MigrateModuleDatabaseAsync<TContext>(IServiceProvider services, CancellationToken cancellationToken)
        where TContext : DbContext
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        if (!IsConfigured(configuration) || !configuration.GetValue<bool>(MigrateOnStartupKey))
        {
            return;
        }

        // Checked for this build already (noted outside the database, so a start that has nothing to apply doesn't
        // wake the serverless database): the note holds the module assembly's build id, which changes whenever its
        // migrations do. No durable cache (local, tests): always checked.
        var notes = services.GetService<IDurableCache>();
        var noteKey = $"migrated-{typeof(TContext).Name}";
        var build = typeof(TContext).Assembly.ManifestModule.ModuleVersionId.ToString("N");
        if (notes is { Enabled: true } && await notes.ReadAsync<string>(noteKey, cancellationToken) == build)
        {
            return;
        }

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ModuleDatabase));
        var environment = scope.ServiceProvider.GetRequiredService<IHostEnvironment>();

        var pending = (await db.Database.GetPendingMigrationsAsync(cancellationToken)).ToList();
        if (pending.Count > 0)
        {
            logger.LogInformation("Applying {Count} migration(s) for {Context} ({Environment}): {Migrations}",
                pending.Count, typeof(TContext).Name, environment.EnvironmentName, string.Join(", ", pending));
            await db.Database.MigrateAsync(cancellationToken);
        }

        if (notes is { Enabled: true })
        {
            await notes.WriteAsync(noteKey, build, MigrationNoteValidFor, cancellationToken);
        }
    }
}
