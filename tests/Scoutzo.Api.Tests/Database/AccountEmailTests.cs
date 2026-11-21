using System.Net;
using System.Net.Http.Json;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class AccountEmailTests(SqlServerFixture db)
{
    private const string ConfirmSubject = "Confirm your email for Scoutzo";
    private const string ResetSubject = "Reset your Scoutzo password";

    [Fact]
    public async Task Sign_up_sends_a_confirmation_link_that_confirms_the_email()
    {
        var email = ApiClient.NewEmail();
        var client = ApiClient.Create(db.Factory);
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password, displayName = "Asha <b>" })).EnsureSuccessStatusCode();

        // Option A: the account works straight away, unconfirmed.
        var me = await (await client.GetAsync("/api/users/me")).Json();
        Assert.False(me.GetProperty("emailConfirmed").GetBoolean());

        var message = Assert.Single(db.Emails.To(email));
        Assert.Equal(ConfirmSubject, message.Subject);
        Assert.Contains("Asha <b>", message.Paragraphs[0]); // plain text; the template encodes it
        var (path, userId, token) = db.Emails.LatestLink(email, ConfirmSubject);
        Assert.Equal("/verify-email", path);
        Assert.Equal("https", message.Action!.Url.Scheme);
        Assert.Equal("scoutzo.test", message.Action.Url.Host);

        // The link works signed out, too.
        var anonymous = ApiClient.Create(db.Factory);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync("/api/auth/verify-email", new { userId, token })).StatusCode);
        Assert.True((await (await client.GetAsync("/api/users/me")).Json()).GetProperty("emailConfirmed").GetBoolean());

        // Opening it again is fine; resending does nothing once confirmed.
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync("/api/auth/verify-email", new { userId, token })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/users/me/verification-email", null)).StatusCode);
        Assert.Single(db.Emails.To(email));
    }

    [Fact]
    public async Task A_tampered_or_foreign_confirmation_link_is_rejected()
    {
        var email = ApiClient.NewEmail();
        (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password })).EnsureSuccessStatusCode();
        var (_, userId, token) = db.Emails.LatestLink(email, ConfirmSubject);
        var client = ApiClient.Create(db.Factory);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/verify-email", new { userId, token = token[..^4] + "AAAA" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/verify-email", new { userId, token = "not base64!" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/verify-email", new { userId = Guid.NewGuid(), token })).StatusCode);

        // Another account's token doesn't confirm this one.
        var other = ApiClient.NewEmail();
        (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", new { email = other, password = ApiClient.Password })).EnsureSuccessStatusCode();
        var (_, otherId, _) = db.Emails.LatestLink(other, ConfirmSubject);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/verify-email", new { userId = otherId, token })).StatusCode);
    }

    [Fact]
    public async Task Resending_the_confirmation_is_limited_to_once_a_minute()
    {
        var email = ApiClient.NewEmail();
        var client = ApiClient.Create(db.Factory);
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsync("/api/users/me/verification-email", null)).StatusCode);

        Assert.Single(db.Emails.To(email)); // the sign-up email was less than a minute ago
        Assert.Equal(HttpStatusCode.Unauthorized, (await ApiClient.Create(db.Factory).PostAsync("/api/users/me/verification-email", null)).StatusCode);
    }

    [Fact]
    public async Task Forgot_password_answers_the_same_whether_or_not_the_account_exists()
    {
        var unknown = ApiClient.NewEmail();
        var response = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/forgot-password", new { email = unknown });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(db.Emails.To(unknown));
        Assert.Equal(HttpStatusCode.Accepted, (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/forgot-password", new { email = "" })).StatusCode);
    }

    [Fact]
    public async Task Password_reset_link_sets_a_new_password_once_and_confirms_the_email()
    {
        var email = ApiClient.NewEmail();
        var original = ApiClient.Create(db.Factory);
        (await original.PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password })).EnsureSuccessStatusCode();

        var forgot = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/forgot-password", new { email = email.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.Accepted, forgot.StatusCode);
        var (path, userId, token) = db.Emails.LatestLink(email, ResetSubject);
        Assert.Equal("/reset-password", path);

        var client = ApiClient.Create(db.Factory);
        var weak = await client.PostAsJsonAsync("/api/auth/reset-password", new { userId, token, password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.True((await weak.Json()).GetProperty("errors").TryGetProperty("password", out _));

        const string newPassword = "a brand new passphrase";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/reset-password", new { userId, token, password = newPassword })).StatusCode);

        // Used once only.
        var reused = await client.PostAsJsonAsync("/api/auth/reset-password", new { userId, token, password = "another new passphrase" });
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
        Assert.Equal("This link is invalid or has expired", (await reused.Json()).GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiClient.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = newPassword })).StatusCode);
        Assert.True((await (await client.GetAsync("/api/users/me")).Json()).GetProperty("emailConfirmed").GetBoolean());
    }

    [Fact]
    public async Task Password_reset_unlocks_a_locked_account()
    {
        var email = ApiClient.NewEmail();
        (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password })).EnsureSuccessStatusCode();
        var client = ApiClient.Create(db.Factory);
        for (var i = 0; i < 5; i++)
        {
            await client.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong password!" });
        }

        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiClient.Password })).StatusCode);

        (await client.PostAsJsonAsync("/api/auth/forgot-password", new { email })).EnsureSuccessStatusCode();
        var (_, userId, token) = db.Emails.LatestLink(email, ResetSubject);
        const string newPassword = "unlocked at last, thanks";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/reset-password", new { userId, token, password = newPassword })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = newPassword })).StatusCode);
    }

    [Fact]
    public async Task Email_endpoints_need_the_csrf_header()
    {
        var response = await ApiClient.Create(db.Factory, csrf: false).PostAsJsonAsync("/api/auth/forgot-password", new { email = ApiClient.NewEmail() });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
