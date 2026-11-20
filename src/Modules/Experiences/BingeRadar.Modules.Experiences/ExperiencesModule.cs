using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.BuildingBlocks.Persistence;
using BingeRadar.Modules.Experiences.Application;
using BingeRadar.Modules.Experiences.Contracts;
using BingeRadar.Modules.Experiences.Endpoints;
using BingeRadar.Modules.Experiences.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BingeRadar.Modules.Experiences;

/// <summary>Things to do (ideas, places and events) tagged by occasion, category and who they suit; the experience catalog behind discovery and plans.</summary>
public sealed class ExperiencesModule : IModule
{
    public string Name => "experiences";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<ExperiencesDbContext>(ExperiencesDbContext.Schema);

        // SQL Server when ConnectionStrings:BingeRadar is set, otherwise the in-memory seed ideas.
        services.AddSingleton<SeedExperienceSource>();
        services.AddScoped<EfExperienceSource>();
        services.AddScoped<IExperienceSource>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<EfExperienceSource>()
            : sp.GetRequiredService<SeedExperienceSource>());

        services.AddScoped<ExperiencesService>();
        services.AddScoped<IExperienceQueries>(sp => sp.GetRequiredService<ExperiencesService>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapExperiencesEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<ExperiencesDbContext>(services, cancellationToken);
}
