using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Collections.Application;
using BingeRadar.Modules.Collections.Contracts;
using BingeRadar.Modules.Collections.Endpoints;
using BingeRadar.Modules.Collections.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BingeRadar.Modules.Collections;

/// <summary>Saved items in named collections (a default Watchlist plus user collections) for titles and, later, experiences.</summary>
public sealed class CollectionsModule : IModule
{
    public string Name => "collections";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<CollectionsDbContext>(CollectionsDbContext.Schema);
        services.AddOptions<Limits>().Bind(configuration.GetSection("Collections:Limits"));
        services.AddScoped<CollectionsService>();
        services.AddScoped<ISavedItemsQueries>(sp => sp.GetRequiredService<CollectionsService>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCollectionsEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<CollectionsDbContext>(services, cancellationToken);
}
