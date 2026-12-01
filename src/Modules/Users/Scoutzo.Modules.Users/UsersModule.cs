using Scoutzo.BuildingBlocks.Modules;
using Scoutzo.BuildingBlocks.Persistence;
using Scoutzo.BuildingBlocks.Settings;
using Scoutzo.Modules.Users.Contracts;
using Scoutzo.Modules.Users.DataObjects;
using Scoutzo.Modules.Users.Endpoints;
using Scoutzo.Modules.Users.Managers;
using Scoutzo.Modules.Users.Managers.Identity;
using Scoutzo.Modules.Users.Repositories;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Users;

/// <summary>Accounts (ASP.NET Core Identity), profiles and preferences.</summary>
public sealed class UsersModule : IModule
{
    public const string AuthCookieName = "scoutzo.auth";

    public string Name => "users";

    public void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddModuleDbContext<UsersDbContext>(UsersDbContext.Schema);

        // The key ring that protects the auth cookie and email-link tokens. Kept in the database (users.DataProtectionKeys)
        // when one is configured, so sign-ins and links survive restarts, scale-to-zero and multiple replicas.
        // Decided at resolve time, so test hosts can override the connection string.
        services.AddDataProtection().SetApplicationName("Scoutzo");
        // Data Protection reads its key ring as the app starts. With the ring in the database that woke the serverless
        // database on every start, even for visitors who never sign in: the ring is now read on first use instead
        // (a sign-in cookie, an email link). Nothing about the keys or their protection changes.
        foreach (var warmUp in services.Where(d => d.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)
                     && d.ImplementationType?.Name == "DataProtectionHostedService").ToList())
        {
            services.Remove(warmUp);
        }
        services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp => new ConfigureOptions<KeyManagementOptions>(options =>
        {
            if (ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>()))
            {
                options.XmlRepository = new EntityFrameworkCoreXmlRepository<UsersDbContext>(sp, sp.GetRequiredService<ILoggerFactory>());
            }
        }));

        services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        services.AddAuthorization();
        services.AddIdentityCore<ScoutzoUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                // Length over composition rules (NIST SP 800-63B).
                // Owner's rule (2026-11-21): at least 8 characters with an uppercase letter, a number and a special character.
                // The web form shows the same rules with a strength bar (web/src/lib/password-rules.ts).
                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Password.RequireLowercase = false;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                // Option A: accounts work before the email is confirmed; reminders and other mail wait for it.
                options.SignIn.RequireConfirmedEmail = false;
                options.Tokens.EmailConfirmationTokenProvider = EmailConfirmationTokenProvider.ProviderName;
            })
            .AddEntityFrameworkStores<UsersDbContext>()
            .AddSignInManager()
            .AddErrorDescriber<ScoutzoIdentityErrors>()
            .AddDefaultTokenProviders()
            .AddTokenProvider<EmailConfirmationTokenProvider>(EmailConfirmationTokenProvider.ProviderName);

        // Password-reset links (default provider) are short-lived; confirmation links last longer.
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(AccountEmails.ResetLinkHours));
        services.Configure<EmailConfirmationTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromDays(AccountEmails.VerificationLinkDays));

        services.AddMemoryCache();
        services.AddSettings<AppLinkOptions>(configuration, AppLinkOptions.Section);
        // Repositories: preferences in SQL Server when a database is configured (signing in needs one anyway).
        services.AddSingleton<EmptyPreferencesRepository>();
        services.AddScoped<PreferencesRepository>();
        services.AddScoped<IPreferencesRepository>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<PreferencesRepository>()
            : sp.GetRequiredService<EmptyPreferencesRepository>());

        // Managers (Identity's UserManager/SignInManager are the account store; see AccountManager)
        services.AddScoped<AccountEmails>();
        services.AddScoped<AccountManager>();
        services.AddScoped<PreferencesManager>();
        services.AddScoped<IUserPreferencesQueries>(sp => sp.GetRequiredService<PreferencesManager>());

        // Recent searches (signed-in users only; nothing without a database)
        services.AddSingleton<EmptySearchHistoryRepository>();
        services.AddScoped<SearchHistoryRepository>();
        services.AddScoped<ISearchHistoryRepository>(sp => ModuleDatabase.IsConfigured(sp.GetRequiredService<IConfiguration>())
            ? sp.GetRequiredService<SearchHistoryRepository>()
            : sp.GetRequiredService<EmptySearchHistoryRepository>());
        services.AddScoped<RecentSearchesManager>();
        services.AddScoped<IRecentSearches>(sp => sp.GetRequiredService<RecentSearchesManager>());

        // Contact details for a user's own opted-in notifications (plan reminders)
        services.AddScoped<UserContactsManager>();
        services.AddScoped<IUserContacts>(sp => sp.GetRequiredService<UserContactsManager>());

        services.ConfigureApplicationCookie(cookie =>
        {
            cookie.Cookie.Name = AuthCookieName;
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            // HTTPS-only wherever the request is HTTPS (always in production); local http://localhost still works.
            cookie.Cookie.SecurePolicy = Microsoft.AspNetCore.Http.CookieSecurePolicy.SameAsRequest;
            cookie.ExpireTimeSpan = TimeSpan.FromDays(30);
            cookie.SlidingExpiration = true;
            // An API: answer 401/403 instead of redirecting to a login page.
            cookie.Events = new CookieAuthenticationEvents
            {
                OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                },
                OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                },
            };
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapUsersEndpoints();
        endpoints.MapPreferencesEndpoints();
        endpoints.MapRecentSearchesEndpoints();
    }

    public Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        ModuleDatabase.MigrateModuleDatabaseAsync<UsersDbContext>(services, cancellationToken);
}
