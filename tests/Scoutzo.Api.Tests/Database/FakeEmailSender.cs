using System.Collections.Concurrent;
using System.Web;
using Scoutzo.Modules.Notifications.Contracts;

namespace Scoutzo.Api.Tests.Database;

/// <summary>Records emails instead of sending them. Shared by all database tests, so look messages up by address.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();
    private readonly ConcurrentDictionary<string, int> _attempts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, bool> _failing = new(StringComparer.OrdinalIgnoreCase);

    public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _attempts.AddOrUpdate(message.ToAddress, 1, (_, n) => n + 1);
        if (_failing.ContainsKey(message.ToAddress))
        {
            return Task.FromResult(EmailSendStatus.Failed);
        }

        _sent.Enqueue(message);
        return Task.FromResult(EmailSendStatus.Sent);
    }

    /// <summary>Makes the provider refuse every email to this address (or accept them again).</summary>
    public void Fail(string address, bool failing = true)
    {
        if (failing)
        {
            _failing[address] = true;
        }
        else
        {
            _failing.TryRemove(address, out _);
        }
    }

    /// <summary>How many times sending to this address was tried (sent or refused).</summary>
    public int Attempts(string address) => _attempts.GetValueOrDefault(address);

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
