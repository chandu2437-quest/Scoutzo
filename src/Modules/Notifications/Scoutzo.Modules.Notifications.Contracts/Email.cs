namespace Scoutzo.Modules.Notifications.Contracts;

/// <summary>A button in an email, e.g. "Confirm email" with its link.</summary>
public sealed record EmailAction(string Label, Uri Url);

/// <summary>
/// A transactional email in Scoutzo's standard layout. The Notifications module renders the HTML and plain-text versions;
/// senders provide only the words. Text is plain (never HTML): it is encoded when rendered.
/// </summary>
/// <param name="ToAddress">Recipient address.</param>
/// <param name="ToName">Recipient name, or null.</param>
/// <param name="Subject">Subject line.</param>
/// <param name="Heading">Large heading at the top of the email.</param>
/// <param name="Paragraphs">Body paragraphs, in order.</param>
/// <param name="Action">Optional main button.</param>
/// <param name="Footnote">Optional small print under the button (e.g. how long a link works).</param>
public sealed record EmailMessage(
    string ToAddress,
    string? ToName,
    string Subject,
    string Heading,
    IReadOnlyList<string> Paragraphs,
    EmailAction? Action = null,
    string? Footnote = null);

public enum EmailSendStatus
{
    Sent,

    /// <summary>No email provider is configured (local development, tests): nothing was sent.</summary>
    NotConfigured,

    /// <summary>The provider refused or couldn't be reached. Already logged; callers decide whether that matters.</summary>
    Failed,
}

/// <summary>Sends transactional email (account verification, password resets, reminders). Never used for marketing.</summary>
public interface IEmailSender
{
    Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
