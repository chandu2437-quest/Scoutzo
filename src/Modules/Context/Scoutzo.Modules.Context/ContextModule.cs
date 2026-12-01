using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Context.BusinessObjects;
using Scoutzo.Modules.Context.Contracts;
using Scoutzo.Modules.Context.Endpoints;
using Scoutzo.Modules.Context.ExternalServices.NagerDate;
using Scoutzo.Modules.Context.Managers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;

namespace Scoutzo.Modules.Context;

/// <summary>Context for discovery: regional holidays, long weekends and seasonal campaigns (spec V3 §2).</summary>
public sealed class ContextModule : IModule
{
    public string Name => "context";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddSettings<ContextOptions>(configuration, ContextOptions.Section);
        services.AddSettings<NagerDateOptions>(configuration, NagerDateOptions.Section);

        // External services: one retry at most, short timeout (the homepage never waits long for holidays).
        services.AddHttpClient<IHolidayFeed, NagerDateClient>((sp, http) =>
            {
                http.BaseAddress = sp.GetRequiredService<IOptions<NagerDateOptions>>().Value.BaseUrl;
                http.Timeout = TimeSpan.FromSeconds(5);
            })
            .TrackProviderHealth("nager-date", "Nager.Date holidays", _ => true) // a public feed: no key
            .AddStandardResilienceHandler(o => o.Retry.MaxRetryAttempts = 1);

        // Feature flags (FeatureManagement:V3.*), shared with the web so new screens ship switched off until ready.
        services.AddFeatureManagement();

        // Managers (the contract is answered by the manager)
        services.AddScoped<ISeasonalContext, SeasonManager>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapContextEndpoints();
    }
}
