using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Travel.BusinessObjects;
using Scoutzo.Modules.Travel.Endpoints;
using Scoutzo.Modules.Travel.Managers;
using Scoutzo.Modules.Travel.Repositories;

namespace Scoutzo.Modules.Travel;

/// <summary>Trips: a destination catalogue with spatial search, and trip discovery from a starting city (optional destination, days, party, way of travelling, budget).</summary>
public sealed class TravelModule : IModule
{
    public string Name => "travel";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddSettings<TravelOptions>(configuration, TravelOptions.Section);
        services.AddModuleDbContext<TravelDbContext>(TravelDbContext.Schema, sql => sql.UseNetTopologySuite());

        // Repositories: SQL Server (spatial search in the database) when ConnectionStrings:Scoutzo is set, otherwise the
        // in-memory seed catalogue. Either way answers are kept in memory (Travel:CacheMinutes).
        services.AddScoped<EfDestinationsRepository>();
        services.AddSingleton<SeedDestinationsRepository>();
        services.AddScoped<IDestinationsRepository>(sp => new CachedDestinationsRepository(
            ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
                ? sp.GetRequiredService<EfDestinationsRepository>()
                : sp.GetRequiredService<SeedDestinationsRepository>(),
            sp.GetRequiredService<IMemoryCache>(), sp.GetRequiredService<IOptions<TravelOptions>>()));

        // Managers
        services.AddScoped<TripsManager>();
        services.AddScoped<ItineraryManager>();
        services.AddScoped<TripPricesManager>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapTravelEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<TravelDbContext>(services, cancellationToken);
}
