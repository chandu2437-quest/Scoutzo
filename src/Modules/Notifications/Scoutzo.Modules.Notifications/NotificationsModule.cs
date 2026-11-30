using Scoutzo.BuildingBlocks.Http;
using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Notifications.Contracts;
using Scoutzo.Modules.Notifications.ExternalServices;
using Scoutzo.Modules.Notifications.ExternalServices.ZeptoMail;
using Scoutzo.Modules.Notifications.Managers;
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
        // Managers
        services.AddSettings<EmailOptions>(configuration, EmailOptions.Section);
        services.AddScoped<IEmailSender, EmailManager>();

        // External services: ZeptoMail when ZeptoMail:ApiKey is set (user-secrets / Key Vault), otherwise one that only logs.
        // Read at resolve time so test hosts can override it.
        services.AddSettings<ZeptoMailOptions>(configuration, ZeptoMailOptions.Section);
        services.AddHttpClient<ZeptoMailClient>((sp, http) =>
        {
            http.BaseAddress = sp.GetRequiredService<IOptions<ZeptoMailOptions>>().Value.BaseUrl;
            http.Timeout = TimeSpan.FromSeconds(15);
        })
            .TrackProviderHealth("zeptomail", "ZeptoMail", sp => sp.GetRequiredService<IOptions<ZeptoMailOptions>>().Value.IsConfigured);
        services.AddSingleton<NotConfiguredEmailDelivery>();
        services.AddScoped<IEmailDeliveryService>(sp => sp.GetRequiredService<IOptions<ZeptoMailOptions>>().Value.IsConfigured
            ? sp.GetRequiredService<ZeptoMailClient>()
            : sp.GetRequiredService<NotConfiguredEmailDelivery>());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
    }
}
