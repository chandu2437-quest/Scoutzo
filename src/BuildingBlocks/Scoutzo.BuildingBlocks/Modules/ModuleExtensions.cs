using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Scoutzo.BuildingBlocks.Persistence;

namespace Scoutzo.BuildingBlocks.Modules;

public static class ModuleExtensions
{
    public static IServiceCollection AddScoutzoModules(
        this IServiceCollection services, IConfiguration configuration, IReadOnlyList<IModule> modules)
    {
        var duplicate = modules.GroupBy(m => m.Name).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException($"Module name '{duplicate.Key}' is registered more than once.");
        }

        services.AddSingleton(modules);
        services.AddDurableCache();
        foreach (var module in modules)
        {
            module.RegisterServices(services, configuration);
        }

        // Data Protection reads its key ring as the app starts. With the ring in the database (Users) that woke the
        // serverless database on every start of the API and every run of the Worker, even when nobody signs in: the
        // ring is read on first use instead (a sign-in cookie, an email link). Done after every module has registered,
        // because AddAuthentication and Identity add the warm-up back when it is missing. Nothing about the keys changes.
        foreach (var warmUp in services.Where(d => d.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
                     && d.ImplementationType?.Name == "DataProtectionHostedService").ToList())
        {
            services.Remove(warmUp);
        }

        return services;
    }

    public static IEndpointRouteBuilder MapScoutzoModules(this IEndpointRouteBuilder endpoints)
    {
        foreach (var module in endpoints.ServiceProvider.GetRequiredService<IReadOnlyList<IModule>>())
        {
            module.MapEndpoints(endpoints);
        }

        return endpoints;
    }

    public static async Task InitializeScoutzoModulesAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        foreach (var module in app.Services.GetRequiredService<IReadOnlyList<IModule>>())
        {
            await module.InitializeAsync(app.Services, cancellationToken);
        }
    }
}
