using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.Modules.Notifications.Contracts;
using Scoutzo.Modules.Notifications.Infrastructure.Email;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Notifications;

/// <summary>Alert rules and delivery (email, push). Today: transactional email through <see cref="IEmailSender"/>.</summary>
public sealed class NotificationsModule : IModule
{
    public string Name => "notifications";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        // ZeptoMail when ZeptoMail:ApiKey is set (user-secrets / Key Vault), otherwise a sender that only logs.
        // Read at resolve time so test hosts can override it.
        services.AddOptions<EmailOptions>().Bind(configuration.GetSection(EmailOptions.Section));
        services.AddOptions<ZeptoMailOptions>().Bind(configuration.GetSection(ZeptoMailOptions.Section));
        services.AddHttpClient<ZeptoMailEmailSender>((sp, http) =>
        {
            http.BaseAddress = sp.GetRequiredService<IOptions<ZeptoMailOptions>>().Value.BaseUrl;
            http.Timeout = TimeSpan.FromSeconds(15);
        });
        services.AddSingleton<NotConfiguredEmailSender>();
        services.AddScoped<IEmailSender>(sp => sp.GetRequiredService<IOptions<ZeptoMailOptions>>().Value.IsConfigured
            ? sp.GetRequiredService<ZeptoMailEmailSender>()
            : sp.GetRequiredService<NotConfiguredEmailSender>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
