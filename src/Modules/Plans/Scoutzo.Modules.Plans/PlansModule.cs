using Scoutzo.BuildingBlocks.Jobs;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.Modules.Plans.Endpoints;
using Scoutzo.Modules.Plans.ExternalServices.WakeupNote;
using Scoutzo.Modules.Plans.Managers;
using Scoutzo.Modules.Plans.Repositories;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Plans;

/// <summary>Plans: dated, ordered lists of ideas, titles and custom items with local times, budget and status (draft, scheduled, completed, cancelled).</summary>
public sealed class PlansModule : IModule
{
    public string Name => "plans";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<PlansDbContext>(PlansDbContext.Schema);

        // Repositories
        services.AddScoped<IPlansRepository, PlansRepository>();
        services.AddScoped<IRsvpRepository, RsvpRepository>();
        services.AddScoped<IReminderRepository, ReminderRepository>();

        // Managers
        services.AddOptions<Limits>().Bind(configuration.GetSection("Plans:Limits"));
        services.AddMemoryCache();
        services.AddScoped<PlansManager>();
        services.AddScoped<RsvpManager>();

        // Reminders (Sprint 4): opted in on the plan page, sent by the Worker host's run of PlanRemindersJob.
        services.AddOptions<ReminderOptions>()
            .Bind(configuration.GetSection(ReminderOptions.Section))
            .PostConfigure(o => o.PublicUrl ??= configuration.GetValue<Uri?>("App:PublicUrl"));
        services.AddSingleton<IReminderWakeupNote>(sp =>
            sp.GetRequiredService<IOptions<ReminderOptions>>().Value.WakeupBlobUri is { IsAbsoluteUri: true } blob
                ? new BlobReminderWakeupNote(blob, sp.GetRequiredService<ILogger<BlobReminderWakeupNote>>())
                : new NoReminderWakeupNote());
        services.AddScoped<ReminderNudge>();
        services.AddScoped<RemindersManager>();
        services.AddScoped<IScheduledJob, PlanRemindersJob>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPlansEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<PlansDbContext>(services, cancellationToken);
}
