using BingeRadar.BuildingBlocks.Modules;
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
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
