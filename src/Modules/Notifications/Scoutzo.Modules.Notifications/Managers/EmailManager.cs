using System.ComponentModel.DataAnnotations;
using Scoutzo.Modules.Notifications.BusinessObjects;
using Scoutzo.Modules.Notifications.Contracts;
using Scoutzo.Modules.Notifications.ExternalServices;
using Microsoft.Extensions.Options;

namespace Scoutzo.Modules.Notifications.Managers;

/// <summary>Configuration section <c>Email</c>: who emails come from.</summary>
internal sealed class EmailOptions
{
    public const string Section = "Email";

    /// <summary>Must be an address allowed in the ZeptoMail Mail Agent, on a verified domain.</summary>
    [Required, EmailAddress]
    public string FromAddress { get; set; } = "noreply@scoutzo.app";

    [Required]
    public string FromName { get; set; } = "Scoutzo";
}

/// <summary>
/// Transactional email for other modules (<see cref="IEmailSender"/>): renders Scoutzo's layout and hands the result to the
/// configured delivery service (ZeptoMail, or one that only logs when no key is set).
/// </summary>
internal sealed class EmailManager(IEmailDeliveryService delivery, IOptions<EmailOptions> options) : IEmailSender
{
    public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var from = options.Value;
        var email = new OutgoingEmail(
            from.FromAddress,
            from.FromName,
            message.ToAddress,
            message.ToName,
            message.Subject,
            EmailTemplate.Html(message),
            EmailTemplate.Text(message));
        return delivery.DeliverAsync(email, cancellationToken);
    }
}
