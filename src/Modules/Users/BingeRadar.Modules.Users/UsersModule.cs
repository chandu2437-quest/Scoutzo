using BingeRadar.BuildingBlocks.Modules;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.Modules.Users;

/// <summary>User profiles, preferences, markets and the streaming services each user subscribes to.</summary>
public sealed class UsersModule : IModule
{
    public string Name => "users";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
