using System.ComponentModel.DataAnnotations;
using System.Text;
using Scoutzo.Modules.Notifications.Contracts;
using Scoutzo.Modules.Users.DataObjects;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Users.Managers;

/// <summary>Configuration section <c>App</c>: where the web app lives, for links in emails.</summary>
internal sealed class AppLinkOptions
{
    public const string Section = "App";

    /// <summary>The web app's public address, e.g. https://scoutzo.app (local: http://localhost:3000).</summary>
    [Required]
    public Uri? PublicUrl { get; set; }
}

/// <summary>
/// Account emails: confirm your email, reset your password. Links point at the web app and carry an Identity token
/// (base64url-encoded). The same kind of email goes to the same account at most once a minute, so the endpoints
/// can't be used to flood someone's inbox.
/// </summary>
internal sealed class AccountEmails(
    UserManager<ScoutzoUser> users,
    IEmailSender sender,
    IOptions<AppLinkOptions> app,
    IMemoryCache recentlySent,
    ILogger<AccountEmails> logger)
{
    public const int VerificationLinkDays = 3;
    public const int ResetLinkHours = 2;

    private static readonly TimeSpan MinimumGap = TimeSpan.FromMinutes(1);

    public async Task SendVerificationAsync(ScoutzoUser user, CancellationToken cancellationToken)
    {
        if (user.EmailConfirmed || !TryReserve("verify", user.Id))
        {
            return;
        }

        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        if (Link("verify-email", user.Id, token) is not { } link)
        {
            return;
        }

        await SendAsync(new EmailMessage(
            user.Email!,
            FullName(user),
            "Confirm your email for Scoutzo",
            "Confirm your email",
            [
                $"Hi {Greeting(user)}, thanks for joining Scoutzo.",
                "Please confirm this is your email address, so we can send you plan reminders and help you back into your account if you ever forget your password.",
            ],
            new EmailAction("Confirm email", link),
            $"This link works for {VerificationLinkDays} days. If you didn't create a Scoutzo account, you can ignore this email."),
            cancellationToken);
    }

    public async Task SendPasswordResetAsync(ScoutzoUser user, CancellationToken cancellationToken)
    {
        if (!TryReserve("reset", user.Id))
        {
            return;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        if (Link("reset-password", user.Id, token) is not { } link)
        {
            return;
        }

        await SendAsync(new EmailMessage(
            user.Email!,
            FullName(user),
            "Reset your Scoutzo password",
            "Reset your password",
            [
                $"Hi {Greeting(user)}, we received a request to reset the password for your Scoutzo account.",
                "Choose a new password with the button below.",
            ],
            new EmailAction("Choose a new password", link),
            $"This link works for {ResetLinkHours} hours and only once. If you didn't ask for this, ignore this email: your password stays the same."),
            cancellationToken);
    }

    /// <summary>Reverses the encoding used in email links. Null when the value isn't a token we could have sent.</summary>
    public static string? DecodeToken(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 2048)
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(value));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string? FullName(ScoutzoUser user) =>
        user.FirstName is { } first ? $"{first} {user.LastName}".Trim() : user.DisplayName;

    private static string Greeting(ScoutzoUser user) => user.FirstName ?? user.DisplayName ?? "there";

    private Uri? Link(string page, Guid userId, string token)
    {
        if (app.Value.PublicUrl is not { IsAbsoluteUri: true } baseUrl)
        {
            logger.LogWarning("Account email not sent: set App:PublicUrl (the web app's address) so its link has somewhere to go");
            return null;
        }

        var root = baseUrl.AbsoluteUri.EndsWith('/') ? baseUrl : new Uri(baseUrl.AbsoluteUri + "/");
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        return new Uri(root, $"{page}?user={userId}&token={encoded}");
    }

    private async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var status = await sender.SendAsync(message, cancellationToken);
        if (status == EmailSendStatus.Failed)
        {
            logger.LogWarning("Account email failed to send: {Subject}", message.Subject);
        }
    }

    private bool TryReserve(string purpose, Guid userId)
    {
        var key = $"account-email:{purpose}:{userId}";
        if (recentlySent.TryGetValue(key, out _))
        {
            return false;
        }

        recentlySent.Set(key, true, MinimumGap);
        return true;
    }
}
