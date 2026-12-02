using Scoutzo.BuildingBlocks.Jobs;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Analytics;
using Scoutzo.Modules.Availability;
using Scoutzo.Modules.Catalog;
using Scoutzo.Modules.Collections;
using Scoutzo.Modules.Context;
using Scoutzo.Modules.Discovery;
using Scoutzo.Modules.Enrichment;
using Scoutzo.Modules.Experiences;
using Scoutzo.Modules.Ingestion;
using Scoutzo.Modules.Notifications;
using Scoutzo.Modules.Plans;
using Scoutzo.Modules.Releases;
using Scoutzo.Modules.Travel;
using Scoutzo.Modules.Users;

// The Worker: runs the modules' scheduled jobs (plan reminders). `--once` runs them once and exits (Azure runs it hourly
// as a Container Apps Job); without it, it runs them every Worker:IntervalMinutes (local development).
// Database migrations are the API's job: the Worker never applies them.
var builder = Host.CreateApplicationBuilder(args).AddScoutzoSharedSettings();
if (args.Contains("--once"))
{
    builder.Configuration[$"{JobRunnerOptions.Section}:{nameof(JobRunnerOptions.Once)}"] = "true";
}

// Modules are registered here (the same list as the API). scripts/new-module.sh adds new ones between the markers.
IModule[] modules =
[
    // <modules>
    new CatalogModule(),
    new AvailabilityModule(),
    new ReleasesModule(),
    new IngestionModule(),
    new EnrichmentModule(),
    new DiscoveryModule(),
    new UsersModule(),
    new NotificationsModule(),
    new CollectionsModule(),
    new ExperiencesModule(),
    new PlansModule(),
    new ContextModule(),
    new TravelModule(),
    new AnalyticsModule(),
    // </modules>
];
builder.Services.AddScoutzoMarkets(builder.Configuration);
builder.Services.AddScoutzoSecurity();
// Modules register some web services (authorization, Identity cookies); routing lets them resolve, though nothing is served.
builder.Services.AddRouting();
builder.Services.AddScoutzoModules(builder.Configuration, modules);
builder.Services.AddSettings<JobRunnerOptions>(builder.Configuration, JobRunnerOptions.Section);
builder.Services.AddHostedService<JobRunner>();

await builder.Build().RunAsync();
