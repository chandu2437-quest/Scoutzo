using System.Collections.Concurrent;
using System.Web;
using Scoutzo.Modules.Notifications.Contracts;

namespace Scoutzo.Api.Tests.Database;

/// <summary>Records emails instead of sending them. Shared by all database tests, so look messages up by address.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        return Task.FromResult(EmailSendStatus.Sent);
    }

    public IReadOnlyList<EmailMessage> To(string address) =>
        _sent.Where(m => string.Equals(m.ToAddress, address, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>The <c>user</c> and <c>token</c> values from the button link of the latest email with this subject.</summary>
    public (string Path, Guid UserId, string Token) LatestLink(string address, string subject)
    {
        var message = To(address).Last(m => m.Subject == subject);
        var url = message.Action!.Url;
        var query = HttpUtility.ParseQueryString(url.Query);
        return (url.AbsolutePath, Guid.Parse(query["user"]!), query["token"]!);
    }
}
