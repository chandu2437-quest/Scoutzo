using System.Reflection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Scoutzo.BuildingBlocks.Jobs;
using Scoutzo.BuildingBlocks.Markets;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.BuildingBlocks.Security;
using Scoutzo.BuildingBlocks.Settings;

namespace Scoutzo.Api.Tests;

/// <summary>
/// The settings files (config/ + each host's appsettings) for every environment, checked the way the apps check them when
/// they start, so a missing, misspelled or out-of-range setting fails the build instead of a deployment. Also: secrets never
/// sit in a file, and every secret the code reads is passed on by the Azure templates.
/// </summary>
public sealed class SettingsTests
{
    public static TheoryData<string, string> HostsAndEnvironments => new()
    {
        { "Api", "Development" }, { "Api", "Staging" }, { "Api", "Production" },
        { "Worker", "Development" }, { "Worker", "Staging" }, { "Worker", "Production" },
    };

    [Theory]
    [MemberData(nameof(HostsAndEnvironments))]
    public void Each_host_starts_with_its_settings_files_in_each_environment(string host, string environment)
    {
        using var app = BuildHost(host, environment);

        // What ValidateOnStart runs when the app starts: strict binding (unknown keys) and every options check.
        var problems = Record.Exception(() => app.Services.GetRequiredService<IStartupValidator>().Validate());

        Assert.True(problems is null, $"{host} in {environment}: {Describe(problems)}");
    }

    [Fact]
    public void Settings_files_hold_no_secrets()
    {
        var secrets = SecretKeys();
        var found = SettingsFiles()
            .SelectMany(file => Flatten(file).Keys.Where(key => secrets.Any(s => Matches(s, key))).Select(key => $"{Relative(file)}: {key}"))
            .ToList();

        Assert.True(found.Count == 0, "Secrets belong in user-secrets / Key Vault, not settings files: " + string.Join(", ", found));
    }

    [Fact]
    public void Every_section_in_the_settings_files_is_one_the_code_reads()
    {
        var known = KnownSections();
        var unknown = SettingsFiles()
            .SelectMany(file => Flatten(file).Keys.Select(k => k.Split(':')[0]).Distinct()
                .Where(section => !known.Contains(section)).Select(section => $"{Relative(file)}: {section}"))
            .ToList();

        Assert.True(unknown.Count == 0, "Sections no code reads (a typo?): " + string.Join(", ", unknown));
    }

    [Theory]
    [InlineData("Api")]
    [InlineData("Worker")]
    public void Host_files_dont_repeat_shared_settings(string host)
    {
        var repeated = new[] { "", ".Development", ".Staging", ".Production" }
            .SelectMany(env =>
            {
                var shared = Flatten(Path.Combine(Root, "config", $"appsettings{env}.json")).Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
                return Flatten(Path.Combine(HostFolder(host), $"appsettings{env}.json")).Keys
                    .Where(shared.Contains).Select(k => $"appsettings{env}.json: {k}");
            })
            .ToList();

        Assert.True(repeated.Count == 0, $"{host} repeats settings that live in config/ (keep one copy): " + string.Join(", ", repeated));
    }

    /// <summary>Secrets the Worker's jobs never use, so its template doesn't get them (least privilege).</summary>
    private static readonly Dictionary<string, string> NotForTheWorker = new()
    {
        ["Tmdb:ReadAccessToken"] = "no catalog imports in the Worker",
        ["Tmdb:ApiKey"] = "no catalog imports in the Worker",
        ["Here:ApiKey"] = "no travel times in reminders",
        ["MovieGlu:Client"] = "showtimes aren't re-checked yet",
        [AdminKeyEndpointFilter.ConfigKey] = "no endpoints",
    };

    /// <summary>Secrets that are deliberately never deployed.</summary>
    private static readonly Dictionary<string, string> NotDeployed = new()
    {
        ["Tmdb:ApiKey"] = "the v3 key is the local alternative to the read token",
        ["AirScraper:ApiKey"] = "trip prices are off in production (LiveData.airscraper) until a paid plan and a decision on the source",
    };

    [Theory]
    [InlineData("Api", "main.bicep")]
    [InlineData("Worker", "worker.bicep")]
    public void Every_secret_is_passed_on_by_the_azure_template(string host, string template)
    {
        var bicep = File.ReadAllText(Path.Combine(Root, "infra", template));
        var missing = SecretKeys()
            .Where(key => !key.Contains('*') && !NotDeployed.ContainsKey(key) && !(host == "Worker" && NotForTheWorker.ContainsKey(key)))
            .Where(key => !bicep.Contains($"name: '{key.Replace(":", "__")}'", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0,
            $"infra/{template} doesn't pass on: {string.Join(", ", missing)}. Add a Key Vault secret + env entry, or list why {host} doesn't need it.");
    }

    [Fact]
    public void Every_country_showtimes_are_on_for_in_production_has_its_movieglu_keys()
    {
        var production = Configuration("Api", "Production");
        var bicep = File.ReadAllText(Path.Combine(Root, "infra", "main.bicep"));
        var countries = production.GetValue<bool>("FeatureManagement:LiveData.movieglu")
            ? production.GetSection("LiveData:Providers:movieglu:Countries").Get<string[]>() ?? []
            : [];
        var missing = countries.SelectMany(c => new[] { $"MovieGlu__Territories__{c}__ApiKey", $"MovieGlu__Territories__{c}__Authorization" })
            .Where(name => !bicep.Contains($"name: '{name}'", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0, "infra/main.bicep is missing MovieGlu keys for: " + string.Join(", ", missing));
    }

    [Fact]
    public void A_misspelled_or_missing_setting_stops_the_app()
    {
        using var typo = BuildHost("Api", "Production", new() { ["Tmdb:Langauge"] = "en-US" });
        using var bad = BuildHost("Api", "Production", new() { ["Email:FromAddress"] = "not an address" });
        using var flagWithoutProvider = BuildHost("Api", "Production", new() { ["FeatureManagement:LiveData.ticketmaster"] = "true" });

        Assert.Contains("Langauge", Describe(Record.Exception(() => typo.Services.GetRequiredService<IStartupValidator>().Validate())));
        Assert.Contains("FromAddress", Describe(Record.Exception(() => bad.Services.GetRequiredService<IStartupValidator>().Validate())));
        Assert.Contains("LiveData", Describe(Record.Exception(() => flagWithoutProvider.Services.GetRequiredService<IStartupValidator>().Validate())));
    }

    // ---- helpers ----

    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Scoutzo.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root (Scoutzo.slnx) not found.");
    }

    private static string HostFolder(string host) => Path.Combine(Root, "src", "Host", $"Scoutzo.{host}");

    private static string Relative(string file) => Path.GetRelativePath(Root, file);

    /// <summary>The host as it starts (settings files only: no user-secrets or environment variables), not yet started.</summary>
    private static IHost BuildHost(string host, string environment, Dictionary<string, string?>? extra = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environment, ContentRootPath = HostFolder(host) });
        AddFiles(builder, host, environment);
        if (extra is not null)
        {
            builder.Configuration.AddInMemoryCollection(extra);
        }

        builder.Services.AddLogging();
        builder.Services.AddScoutzoMarkets(builder.Configuration);
        builder.Services.AddScoutzoSecurity();
        builder.Services.AddRouting();
        builder.Services.AddScoutzoModules(builder.Configuration, Modules());
        if (host == "Worker")
        {
            builder.Services.AddSettings<JobRunnerOptions>(builder.Configuration, JobRunnerOptions.Section);
        }

        return builder.Build();
    }

    private static IConfiguration Configuration(string host, string environment)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environment, ContentRootPath = HostFolder(host) });
        AddFiles(builder, host, environment);
        return builder.Configuration;
    }

    /// <summary>The host's own files, then the shared ones in front of them, exactly as the hosts load them.</summary>
    private static void AddFiles(HostApplicationBuilder builder, string host, string environment)
    {
        builder.Configuration
            .AddJsonFile(Path.Combine(HostFolder(host), "appsettings.json"), optional: false)
            .AddJsonFile(Path.Combine(HostFolder(host), $"appsettings.{environment}.json"), optional: true);
        builder.AddScoutzoSharedSettings();
    }

    private static IModule[] Modules() =>
        [.. ScoutzoAssemblies()
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(IModule).IsAssignableFrom(t) && t is { IsClass: true, IsAbstract: false })
            .Select(t => (IModule)Activator.CreateInstance(t)!)];

    private static IEnumerable<Assembly> ScoutzoAssemblies() =>
        typeof(Program).Assembly.GetReferencedAssemblies()
            .Where(a => a.Name!.StartsWith("Scoutzo.", StringComparison.Ordinal))
            .Select(Assembly.Load)
            .Append(typeof(ScoutzoSettings).Assembly)
            .Distinct();

    /// <summary>Options classes: the ones with a <c>Section</c> constant.</summary>
    private static IEnumerable<(string Section, Type Type)> OptionsClasses() =>
        ScoutzoAssemblies()
            .SelectMany(a => a.GetTypes())
            .Select(t => (Field: t.GetField("Section", BindingFlags.Public | BindingFlags.Static), Type: t))
            .Where(x => x.Field is { IsLiteral: true } && x.Field.FieldType == typeof(string))
            .Select(x => ((string)x.Field!.GetRawConstantValue()!, x.Type));

    /// <summary>Every secret key the code reads ("Section:Property"; "*" for a dictionary key such as a country).</summary>
    private static List<string> SecretKeys() =>
        [.. OptionsClasses().SelectMany(o => Secrets(o.Type, o.Section)),
            $"ConnectionStrings:{ModuleDatabase.ConnectionStringName}",
            AdminKeyEndpointFilter.ConfigKey];

    private static IEnumerable<string> Secrets(Type type, string prefix)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
        {
            var key = $"{prefix}:{property.Name}";
            if (property.GetCustomAttribute<SecretAttribute>() is not null)
            {
                yield return key;
            }
            else if (property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(Dictionary<,>))
            {
                foreach (var inner in Secrets(property.PropertyType.GetGenericArguments()[1], $"{key}:*"))
                {
                    yield return inner;
                }
            }
        }
    }

    private static bool Matches(string pattern, string key)
    {
        var p = pattern.Split(':');
        var k = key.Split(':');
        return p.Length == k.Length && p.Zip(k).All(x => x.First == "*" || string.Equals(x.First, x.Second, StringComparison.OrdinalIgnoreCase));
    }

    private static HashSet<string> KnownSections() =>
    [
        .. OptionsClasses().Select(o => o.Section.Split(':')[0]),
        // Framework sections
        "Logging", "AllowedHosts", "FeatureManagement", "ConnectionStrings",
        // Read directly from configuration
        MarketsExtensions.SectionName, ModuleDatabase.MigrateOnStartupKey.Split(':')[0], AdminKeyEndpointFilter.ConfigKey.Split(':')[0],
        "Cors", "RateLimits", "Experiences",
    ];

    private static IEnumerable<string> SettingsFiles() =>
        Directory.GetFiles(Path.Combine(Root, "config"), "appsettings*.json")
            .Concat(new[] { "Api", "Worker" }.SelectMany(h => Directory.GetFiles(HostFolder(h), "appsettings*.json")));

    private static Dictionary<string, string?> Flatten(string file) =>
        File.Exists(file)
            ? new ConfigurationBuilder().AddJsonFile(file).Build().AsEnumerable()
                .Where(kv => kv.Value is not null).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase)
            : [];

    private static string Describe(Exception? e) => e switch
    {
        null => "",
        AggregateException a => string.Join(" | ", a.InnerExceptions.Select(Describe)),
        OptionsValidationException o => string.Join("; ", o.Failures),
        _ => e.Message + (e.InnerException is null ? "" : " → " + Describe(e.InnerException)),
    };
}
