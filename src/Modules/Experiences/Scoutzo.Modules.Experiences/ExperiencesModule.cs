using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Endpoints;
using Scoutzo.Modules.Experiences.Managers;
using Scoutzo.Modules.Experiences.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Scoutzo.Modules.Experiences;

/// <summary>Things to do (ideas, places and events) tagged by occasion, category and who they suit; the experience catalog behind discovery and plans.</summary>
public sealed class ExperiencesModule : IModule
{
    public string Name => "experiences";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<ExperiencesDbContext>(ExperiencesDbContext.Schema);

        // Repositories: SQL Server when ConnectionStrings:Scoutzo is set, otherwise the in-memory seed ideas.
        services.AddSingleton<SeedExperienceSource>();
        services.AddScoped<EfExperienceSource>();
        services.AddScoped<IExperienceSource>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<EfExperienceSource>()
            : sp.GetRequiredService<SeedExperienceSource>());

        services.AddScoped<IExperiencesRepository, ExperiencesRepository>();

        // Managers (the experience queries contract is answered by the manager)
        services.AddScoped<ExperiencesManager>();
        services.AddScoped<IExperienceQueries>(sp => sp.GetRequiredService<ExperiencesManager>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapExperiencesEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<ExperiencesDbContext>(services, cancellationToken);
}
