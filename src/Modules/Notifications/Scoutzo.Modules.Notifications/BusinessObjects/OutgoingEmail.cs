namespace Scoutzo.Modules.Notifications.BusinessObjects;

/// <summary>An email ready to deliver: addresses plus the rendered HTML and plain-text bodies.</summary>
public sealed record OutgoingEmail(
    string FromAddress,
    string FromName,
    string ToAddress,
    string? ToName,
    string Subject,
    string HtmlBody,
    string TextBody);
