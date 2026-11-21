using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Scoutzo.Modules.Notifications.Application;
using Scoutzo.Modules.Notifications.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Notifications.Infrastructure.Email;

/// <summary>Configuration section <c>Email</c>: who emails come from.</summary>
internal sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary>Must be an address allowed in the ZeptoMail Mail Agent, on a verified domain.</summary>
    public string FromAddress { get; set; } = "noreply@scoutzo.app";

    public string FromName { get; set; } = "Scoutzo";
}

/// <summary>Configuration section <c>ZeptoMail</c>. The key is a secret: user-secrets / Key Vault, never appsettings.</summary>
internal sealed class ZeptoMailOptions
{
    public const string Section = "ZeptoMail";

    /// <summary>The Mail Agent's Send Mail token, with or without its "Zoho-enczapikey " prefix.</summary>
    public string? ApiKey { get; set; }

    /// <summary>The account's data centre: api.zeptomail.com (global), .in (India) or .eu.</summary>
    public Uri BaseUrl { get; set; } = new("https://api.zeptomail.com/");

    /// <summary>provision.sh stores "not-configured" in Key Vault when there is no key yet.</summary>
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey.Trim() != "not-configured";

    public string AuthorizationHeader =>
        ApiKey!.Trim().StartsWith("Zoho-enczapikey ", StringComparison.Ordinal) ? ApiKey.Trim() : $"Zoho-enczapikey {ApiKey!.Trim()}";
}

/// <summary>
/// Sends through ZeptoMail's email API (https://www.zoho.com/zeptomail/help/api/email-sending.html). Open and click tracking
/// are off. No automatic retries: a retried POST could deliver the same email twice, and every caller can resend.
/// Logs never contain the recipient's address or the email's links (they carry one-time tokens).
/// </summary>
internal sealed class ZeptoMailEmailSender(
    HttpClient http,
    IOptions<ZeptoMailOptions> zepto,
    IOptions<EmailOptions> email,
    ILogger<ZeptoMailEmailSender> logger) : IEmailSender
{
    public async Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var from = email.Value;
        var body = new ZeptoMailRequest(
            new ZeptoMailAddress(from.FromAddress, from.FromName),
            [new ZeptoMailRecipient(new ZeptoMailAddress(message.ToAddress, message.ToName))],
            message.Subject,
            EmailTemplate.Html(message),
            EmailTemplate.Text(message),
            TrackClicks: false,
            TrackOpens: false);

        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("v1.1/email", UriKind.Relative))
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.TryAddWithoutValidation("Authorization", zepto.Value.AuthorizationHeader);
        request.Headers.Accept.ParseAdd("application/json");

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return EmailSendStatus.Sent;
            }

            var detail = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError("ZeptoMail refused an email ({Subject}): HTTP {Status} {Detail}",
                message.Subject, (int)response.StatusCode, detail.Length > 500 ? detail[..500] : detail);
            return EmailSendStatus.Failed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "ZeptoMail couldn't be reached ({Subject})", message.Subject);
            return EmailSendStatus.Failed;
        }
    }

    private sealed record ZeptoMailRequest(
        [property: JsonPropertyName("from")] ZeptoMailAddress From,
        [property: JsonPropertyName("to")] IReadOnlyList<ZeptoMailRecipient> To,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("htmlbody")] string HtmlBody,
        [property: JsonPropertyName("textbody")] string TextBody,
        [property: JsonPropertyName("track_clicks")] bool TrackClicks,
        [property: JsonPropertyName("track_opens")] bool TrackOpens);

    private sealed record ZeptoMailRecipient([property: JsonPropertyName("email_address")] ZeptoMailAddress EmailAddress);

    private sealed record ZeptoMailAddress(
        [property: JsonPropertyName("address")] string Address,
        [property: JsonPropertyName("name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name);
}

/// <summary>Used when ZeptoMail isn't configured (local development, tests): logs that an email was skipped.</summary>
internal sealed class NotConfiguredEmailSender(ILogger<NotConfiguredEmailSender> logger) : IEmailSender
{
    public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        logger.LogWarning("Email not sent, ZeptoMail isn't configured (set ZeptoMail:ApiKey): {Subject}", message.Subject);
        return Task.FromResult(EmailSendStatus.NotConfigured);
    }
}
