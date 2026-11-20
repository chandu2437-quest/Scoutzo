using BingeRadar.Modules.Catalog.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace BingeRadar.Api.Tests.Database;

/// <summary>
/// One SQL Server 2025 container for all database tests (needs Docker / OrbStack). The API runs against it with
/// every module's migrations applied, exactly as in development.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    /// <summary>A real catalog title that tests can save.</summary>
    public Guid TitleId { get; private set; }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BingeRadar"] = _container.GetConnectionString() + ";Database=QuestTests",
                ["Database:MigrateOnStartup"] = "true",
                ["Tmdb:ReadAccessToken"] = "",
                ["GooglePlaces:ApiKey"] = "",
                ["Admin:ApiKey"] = "test-admin-key",
                ["RateLimits:AuthPerMinute"] = "1000",
                ["Collections:Limits:MaxCollections"] = "4",
                ["Plans:Limits:MaxItemsPerPlan"] = "5",
            })));

        // Creating a client starts the host, which applies the migrations.
        Factory.CreateClient().Dispose();
        await using var scope = Factory.Services.CreateAsyncScope();
        var importer = scope.ServiceProvider.GetRequiredService<ICatalogImporter>();
        var result = await importer.UpsertAsync(new ImportedCatalogItem(
            "tmdb", new Dictionary<string, string> { ["tmdb"] = "movie:579974" }, "movie", "RRR", "RRR", "te",
            "Two revolutionaries.", new DateOnly(2022, 3, 24), 187, "/poster.jpg", null, 7.8, 1500, 60,
            [new ImportedTerm("action", "Action")], null), CancellationToken.None);
        TitleId = result.ItemId;
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
