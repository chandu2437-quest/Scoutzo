using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BingeRadar.BuildingBlocks.Modules;

public static class ModuleExtensions
{
    public static IServiceCollection AddBingeRadarModules(
        this IServiceCollection services, IConfiguration configuration, IReadOnlyList<IModule> modules)
    {
        var duplicate = modules.GroupBy(m => m.Name).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Module name '{duplicate.Key}' is registered more than once.");
        }

        services.AddSingleton(modules);
        foreach (var module in modules)
        {
            module.RegisterServices(services, configuration);
        }

        return services;
    }

    public static IEndpointRouteBuilder MapBingeRadarModules(this IEndpointRouteBuilder endpoints)
    {
        foreach (var module in endpoints.ServiceProvider.GetRequiredService<IReadOnlyList<IModule>>())
        {
            module.MapEndpoints(endpoints);
        }

        return endpoints;
    }

    public static async Task InitializeBingeRadarModulesAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        foreach (var module in app.Services.GetRequiredService<IReadOnlyList<IModule>>())
        {
            await module.InitializeAsync(app.Services, cancellationToken);
        }
    }
}
