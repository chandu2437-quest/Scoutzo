using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.Modules.Catalog.Application;
using BingeRadar.Modules.Catalog.Endpoints;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.Modules.Catalog;

/// <summary>Titles of every content kind (movie, series, ...), external ids and taxonomy terms (genres, moods, AI tags).</summary>
public sealed class CatalogModule : IModule
{
    public string Name => "catalog";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        // Layer 2: in-memory stub. Layer 3 swaps this for the database-backed implementation.
        services.AddSingleton<ICatalogService, StubCatalogService>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapCatalogEndpoints();
    }
}
