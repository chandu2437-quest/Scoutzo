using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Scoutzo.BuildingBlocks.Settings;

/// <summary>
/// A setting that is a secret (API keys, tokens): it comes from user-secrets locally and Key Vault when deployed, never from
/// a settings file. <c>SettingsTests</c> fails the build when a file holds one, or when a deployment doesn't pass it on.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SecretAttribute : Attribute;

/// <summary>
/// Settings shared by the API and the Worker, and checked settings.
/// <list type="bullet">
/// <item><c>config/appsettings.json</c> holds the shared settings with production's values, and
/// <c>config/appsettings.{Environment}.json</c> only what differs (Development = local, Staging = UAT). Both hosts copy
/// them next to the app as <c>shared/</c> and load them before their own appsettings files, which hold only what that host
/// alone needs.</item>
/// <item>Options are bound strictly (a key the class doesn't have is an error, so typos aren't silently ignored) and
/// validated when the app starts, so a missing or wrong setting stops the app instead of surfacing on a request.</item>
/// </list>
/// </summary>
public static class ScoutzoSettings
{
    /// <summary>The folder next to the app that the shared settings are copied into.</summary>
    public const string SharedFolder = "shared";

    /// <summary>
    /// Loads the shared settings (and the environment's, when there is one) before the host's own appsettings files, so
    /// user-secrets, environment variables (Key Vault references) and the command line still win.
    /// </summary>
    public static TBuilder AddScoutzoSharedSettings<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var folder = Path.Combine(AppContext.BaseDirectory, SharedFolder);
        var sources = builder.Configuration.Sources;
        var at = sources.Select((s, i) => (s, i)).FirstOrDefault(x => x.s is JsonConfigurationSource, (null!, sources.Count)).Item2;
        sources.Insert(at, Json(folder, $"appsettings.{builder.Environment.EnvironmentName}.json", optional: true));
        sources.Insert(at, Json(folder, "appsettings.json", optional: false));
        return builder;
    }

    /// <summary>Binds <typeparamref name="T"/> to <paramref name="section"/> strictly and checks its data annotations when the app starts.</summary>
    public static OptionsBuilder<T> AddSettings<T>(this IServiceCollection services, IConfiguration configuration, string section)
        where T : class =>
        services.AddOptions<T>()
            .Bind(configuration.GetSection(section), o => o.ErrorOnUnknownConfiguration = true)
            .ValidateDataAnnotations()
            .ValidateOnStart();

    private static JsonConfigurationSource Json(string folder, string file, bool optional)
    {
        var source = new JsonConfigurationSource { Path = Path.Combine(folder, file), Optional = optional, ReloadOnChange = false };
        source.ResolveFileProvider();
        return source;
    }
}
