using System.Net;
using System.Text.Json;
using Scoutzo.Modules.Notifications.Contracts;
using Scoutzo.Modules.Notifications.ExternalServices.ZeptoMail;
using Scoutzo.Modules.Notifications.Managers;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Scoutzo.Api.Tests;

public class EmailTests
{
    private static readonly EmailMessage Message = new(
        "asha@example.com",
        "Asha",
        "Confirm your email for Scoutzo",
        "Confirm your email",
        ["Hi <script>alert(1)</script> & friends"],
        new EmailAction("Confirm email", new Uri("https://scoutzo.app/verify-email?user=1&token=abc")),
        "This link works for 3 days.");

    [Fact]
    public async Task ZeptoMail_request_has_the_key_sender_recipient_and_no_tracking()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);
        var sender = CreateSender(handler, apiKey: "secret-token");

        var status = await sender.SendAsync(Message, CancellationToken.None);

        Assert.Equal(EmailSendStatus.Sent, status);
        var request = handler.Last!;
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("https://api.zeptomail.com/v1.1/email", request.RequestUri!.AbsoluteUri);
        Assert.Equal("Zoho-enczapikey secret-token", request.Headers.GetValues("Authorization").Single());

        var body = handler.LastBody!.Value;
        Assert.Equal("noreply@scoutzo.app", body.GetProperty("from").GetProperty("address").GetString());
        Assert.Equal("Scoutzo", body.GetProperty("from").GetProperty("name").GetString());
        var to = body.GetProperty("to")[0].GetProperty("email_address");
        Assert.Equal("asha@example.com", to.GetProperty("address").GetString());
        Assert.Equal("Asha", to.GetProperty("name").GetString());
        Assert.Equal("Confirm your email for Scoutzo", body.GetProperty("subject").GetString());
        Assert.False(body.GetProperty("track_clicks").GetBoolean());
        Assert.False(body.GetProperty("track_opens").GetBoolean());
        Assert.Contains("https://scoutzo.app/verify-email?user=1&amp;token=abc", body.GetProperty("htmlbody").GetString());
        Assert.Contains("Confirm email: https://scoutzo.app/verify-email?user=1&token=abc", body.GetProperty("textbody").GetString());
    }

    [Fact]
    public async Task A_key_that_already_has_its_prefix_is_sent_as_is()
    {
        var handler = new RecordingHandler(HttpStatusCode.Created);

        await CreateSender(handler, apiKey: "Zoho-enczapikey abc123").SendAsync(Message, CancellationToken.None);

        Assert.Equal("Zoho-enczapikey abc123", handler.Last!.Headers.GetValues("Authorization").Single());
    }

    [Fact]
    public async Task A_refused_email_is_reported_as_failed_not_thrown()
    {
        var status = await CreateSender(new RecordingHandler(HttpStatusCode.Unauthorized), "bad").SendAsync(Message, CancellationToken.None);

        Assert.Equal(EmailSendStatus.Failed, status);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("not-configured", false)]
    [InlineData("Zoho-enczapikey abc", true)]
    public void Placeholder_keys_count_as_not_configured(string? key, bool configured) =>
        Assert.Equal(configured, new ZeptoMailOptions { ApiKey = key }.IsConfigured);

    [Fact]
    public void Template_encodes_caller_text()
    {
        var html = EmailTemplate.Html(Message);

        Assert.DoesNotContain("<script>", html);
        Assert.Contains("Hi &lt;script&gt;alert(1)&lt;/script&gt; &amp; friends", html);
        Assert.Contains("This link works for 3 days.", EmailTemplate.Text(Message));
    }

    /// <summary>The email manager (layout, sender) wired to the real ZeptoMail client over a recording handler.</summary>
    private static IEmailSender CreateSender(RecordingHandler handler, string apiKey) =>
        new EmailManager(
            new ZeptoMailClient(
                new HttpClient(handler) { BaseAddress = new Uri("https://api.zeptomail.com/") },
                Options.Create(new ZeptoMailOptions { ApiKey = apiKey }),
                NullLogger<ZeptoMailClient>.Instance),
            Options.Create(new EmailOptions()));

    private sealed class RecordingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Last { get; private set; }

        public JsonElement? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request;
            LastBody = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken)).RootElement.Clone();
            return new HttpResponseMessage(status) { Content = new StringContent("{}") };
        }
    }
}
