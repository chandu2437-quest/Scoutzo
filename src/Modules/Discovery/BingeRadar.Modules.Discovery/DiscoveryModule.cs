using BingeRadar.BuildingBlocks.Modules;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.Modules.Discovery;

/// <summary>Search and recommendations, including natural-language search parsed by an LLM.</summary>
public sealed class DiscoveryModule : IModule
{
    public string Name => "discovery";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
