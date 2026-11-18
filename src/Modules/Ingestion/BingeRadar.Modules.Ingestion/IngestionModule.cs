using BingeRadar.BuildingBlocks.Modules;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.Modules.Ingestion;

/// <summary>Adapters for external data providers (TMDB, Watchmode, ...). Writes to other modules only via their Contracts.</summary>
public sealed class IngestionModule : IModule
{
    public string Name => "ingestion";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
