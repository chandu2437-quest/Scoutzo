using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.BuildingBlocks.Modules;

/// <summary>
/// A self-contained feature area (Catalog, Availability, Notifications, ...).
/// The host only knows this interface. Create new ones with scripts/new-module.sh.
/// </summary>
public interface IModule
{
    /// <summary>Short lowercase name. Also used as the module's database schema and URL segment.</summary>
    string Name { get; }

    void RegisterServices(IServiceCollection services, IConfiguration configuration);

    void MapEndpoints(IEndpointRouteBuilder endpoints);

    /// <summary>Runs once at startup, e.g. to apply this module's database migrations.</summary>
    Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
