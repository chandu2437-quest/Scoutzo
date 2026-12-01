using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Experiences.Contracts;
using Scoutzo.Modules.Experiences.Endpoints;
using Scoutzo.Modules.Experiences.Managers;
using Scoutzo.Modules.Experiences.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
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

        // Repositories. Ideas and templates are editorial: the tables are seeded from the same definitions the code
        // holds (EF fails a migration when they differ) and nothing edits them, so they are served from the code and
        // never wake the database. Experiences:FromDatabase = true reads the tables instead (for when they become editable).
        services.AddSingleton<SeedExperienceSource>();
        // With a database, the published ideas are served from memory (refreshed every 10 minutes; see CachedExperienceSource).
        services.AddMemoryCache();
        services.AddScoped<EfExperienceSource>();
        services.AddScoped(sp => new CachedExperienceSource(
            sp.GetRequiredService<EfExperienceSource>(), sp.GetRequiredService<IMemoryCache>(), sp.GetRequiredService<IConfiguration>()));
        services.AddScoped<IExperienceSource>(sp => FromDatabase(sp)
            ? sp.GetRequiredService<CachedExperienceSource>()
            : sp.GetRequiredService<SeedExperienceSource>());

        services.AddScoped<IExperiencesRepository, ExperiencesRepository>();

        // Experience templates: from SQL Server when configured, otherwise the seed definitions; cached 10 minutes.
        services.AddScoped<EfTemplateSource>();
        services.AddSingleton<SeedTemplateSource>();
        services.AddScoped<ITemplateSource>(sp => FromDatabase(sp)
            ? sp.GetRequiredService<EfTemplateSource>()
            : sp.GetRequiredService<SeedTemplateSource>());
        services.AddScoped<ITemplateRepository, TemplateRepository>();
        services.AddScoped<TemplatesManager>();
        services.AddScoped<IExperienceTemplates>(sp => sp.GetRequiredService<TemplatesManager>());

        // Managers (the experience queries contract is answered by the manager)
        services.AddScoped<ExperiencesManager>();
        services.AddScoped<IExperienceQueries>(sp => sp.GetRequiredService<ExperiencesManager>());
    }

    private static bool FromDatabase(IServiceProvider services)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        return ModuleDatabase.IsConfigured(configuration) && configuration.GetValue("Experiences:FromDatabase", false);
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapExperiencesEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<ExperiencesDbContext>(services, cancellationToken);
}
