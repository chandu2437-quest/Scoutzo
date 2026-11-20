using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Catalog.Application;
using BingeRadar.Modules.Catalog.Contracts;
using BingeRadar.Modules.Catalog.Endpoints;
using BingeRadar.Modules.Catalog.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace BingeRadar.Modules.Catalog;

/// <summary>Titles of every content kind (movie, series, ...), external ids and taxonomy terms (genres, moods, AI tags).</summary>
public sealed class CatalogModule : IModule
{
    public string Name => "catalog";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<CatalogDbContext>(CatalogDbContext.Schema);

        // The endpoints use the database when ConnectionStrings:BingeRadar is set, and the in-memory
        // sample data otherwise (so the API and its tests run without SQL Server).
        services.AddSingleton<StubCatalogService>();
        services.AddScoped<EfCatalogService>();
        services.AddScoped<ICatalogService>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<EfCatalogService>()
            : sp.GetRequiredService<StubCatalogService>());

        // Public contracts for other modules. These always need the database.
        services.AddScoped<ICatalogImporter, CatalogImporter>();
        services.AddScoped<ICatalogQueries, CatalogQueries>();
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
