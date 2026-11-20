using System.Text.Json;
using System.Text.Json.Serialization;
using BingeRadar.BuildingBlocks.Markets;
using BingeRadar.BuildingBlocks.Modules;
using BingeRadar.BuildingBlocks.Security;
using BingeRadar.Modules.Availability;
using BingeRadar.Modules.Catalog;
using BingeRadar.Modules.Collections;
using BingeRadar.Modules.Discovery;
using BingeRadar.Modules.Enrichment;
using BingeRadar.Modules.Experiences;
using BingeRadar.Modules.Ingestion;
using BingeRadar.Modules.Notifications;
using BingeRadar.Modules.Plans;
using BingeRadar.Modules.Releases;
using BingeRadar.Modules.Users;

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
    new NotificationsModule(),
    new CollectionsModule(),
    new ExperiencesModule(),
    new PlansModule(),
    // </modules>
];
builder.Services.AddBingeRadarMarkets(builder.Configuration);
builder.Services.AddBingeRadarSecurity();
builder.Services.AddBingeRadarModules(builder.Configuration, modules);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    // Numbers are numbers: keeps OpenAPI schemas as plain `integer`/`number` instead of `integer | string`.
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Malformed route/query/body values (e.g. ?yearFrom=abc) are client errors: 400, not 500.
    StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();
app.UseCors();
app.UseCsrfHeaderCheck();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.InitializeBingeRadarModulesAsync();

app.MapHealthChecks("/health");
app.MapMarketsEndpoint();
app.MapBingeRadarModules();

app.Run();

public partial class Program;
