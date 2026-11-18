using System.Text.Json;
using System.Text.Json.Serialization;
using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.Modules.Availability;
using BingeRadar.Modules.Catalog;
using BingeRadar.Modules.Discovery;
using BingeRadar.Modules.Enrichment;
using BingeRadar.Modules.Ingestion;
using BingeRadar.Modules.Notifications;
using BingeRadar.Modules.Releases;
using BingeRadar.Modules.Users;
using BingeRadar.Modules.Watchlists;

var builder = WebApplication.CreateBuilder(args);

// Modules are registered here. scripts/new-module.sh adds new ones between the markers.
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
    new WatchlistsModule(),
    new NotificationsModule(),
    // </modules>
];
builder.Services.AddBingeRadarModules(builder.Configuration, modules);

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.InitializeBingeRadarModulesAsync();

app.MapHealthChecks("/health");
app.MapBingeRadarModules();

app.Run();

public partial class Program;
