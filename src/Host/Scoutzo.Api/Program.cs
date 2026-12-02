using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.OpenApi;
using System.Text.Json.Serialization;
using Scoutzo.BuildingBlocks.Http;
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

var builder = WebApplication.CreateBuilder(args).AddScoutzoSharedSettings();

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
    new ContextModule(),
    new TravelModule(),
    new AnalyticsModule(),
    // </modules>
];
builder.Services.AddScoutzoMarkets(builder.Configuration);
builder.Services.AddScoutzoSecurity();
builder.Services.AddScoutzoModules(builder.Configuration, modules);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    // Numbers are numbers: keeps OpenAPI schemas as plain `integer`/`number` instead of `integer | string`.
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
});
builder.Services.AddOpenApi(options =>
{
    // API types are DTOs named "...Dto" in code; the published schema names drop the suffix ("CollectionSummaryDto" → "CollectionSummary").
    options.CreateSchemaReferenceId = type =>
        OpenApiOptions.CreateDefaultSchemaReferenceId(type) is { } id ? DtoSuffix().Replace(id, "") : null;
});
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
app.UseRequestLine();
app.UseCors();
app.UseCsrfHeaderCheck();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

await app.InitializeScoutzoModulesAsync();

app.MapHealthChecks("/health");
app.MapMarketsEndpoint();
app.MapProviderHealthEndpoint();
app.MapScoutzoModules();

app.Run();


/// <summary>The host's entry point (also the type tests start the app with).</summary>
public partial class Program
{
    [GeneratedRegex("Dto(?=[A-Z]|$)", RegexOptions.CultureInvariant)]
    private static partial Regex DtoSuffix();
}
