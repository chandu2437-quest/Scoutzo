using BingeRadar.BuildingBlocks.Modules;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.Modules.Enrichment;

/// <summary>AI enrichment: generates taxonomy tags and embeddings for catalog items.</summary>
public sealed class EnrichmentModule : IModule
{
    public string Name => "enrichment";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
