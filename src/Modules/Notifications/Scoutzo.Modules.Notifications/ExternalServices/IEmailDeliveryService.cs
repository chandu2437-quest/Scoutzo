using Scoutzo.Modules.Notifications.BusinessObjects;
using Scoutzo.Modules.Notifications.Contracts;

namespace Scoutzo.Modules.Notifications.ExternalServices;

/// <summary>Hands a rendered email to an email provider. Never throws for provider failures: returns <see cref="EmailSendStatus.Failed"/>.</summary>
internal interface IEmailDeliveryService
{
    Task<EmailSendStatus> DeliverAsync(OutgoingEmail email, CancellationToken cancellationToken);
}
