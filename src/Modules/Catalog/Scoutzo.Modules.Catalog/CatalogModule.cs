using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Catalog.Contracts;
using Scoutzo.Modules.Catalog.Endpoints;
using Scoutzo.Modules.Catalog.Managers;
using Scoutzo.Modules.Catalog.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Scoutzo.Modules.Catalog;

/// <summary>Titles of every content kind (movie, series, ...), external ids and taxonomy terms (genres, moods, AI tags).</summary>
public sealed class CatalogModule : IModule
{
    public string Name => "catalog";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<CatalogDbContext>(CatalogDbContext.Schema);

        // Repositories: SQL Server when ConnectionStrings:Scoutzo is set, otherwise in-memory sample titles
        // (so the API and its tests run without SQL Server; importing needs the database).
        services.AddSingleton<SampleCatalogRepository>();
        services.AddScoped<CatalogRepository>();
        services.AddScoped<ICatalogRepository>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<CatalogRepository>()
            : sp.GetRequiredService<SampleCatalogRepository>());

        // Managers (the public lookup and import contracts are answered by the manager)
        services.AddScoped<CatalogManager>();
        services.AddScoped<ICatalogQueries>(sp => sp.GetRequiredService<CatalogManager>());
        services.AddScoped<ICatalogImporter>(sp => sp.GetRequiredService<CatalogManager>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCatalogEndpoints();
    }

    public async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        if (!ModuleDatabase.IsConfigured(services.GetRequiredService<IConfiguration>()))
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger<CatalogModule>().LogWarning(
                "No ConnectionStrings:{Name} configured: the catalog serves in-memory sample data.", ModuleDatabase.ConnectionStringName);
            return;
        }

        await ModuleDatabase.MigrateModuleDatabaseAsync<CatalogDbContext>(services, cancellationToken);
    }
}
