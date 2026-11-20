using System.Net;
using System.Net.Http.Json;

namespace BingeRadar.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class AuthTests(SqlServerFixture db)
{
    [Fact]
    public async Task Register_signs_in_with_an_http_only_cookie()
    {
        var client = ApiClient.Create(db.Factory);

        var response = await client.PostAsJsonAsync("/api/auth/register",
            new { email = ApiClient.NewEmail(), password = ApiClient.Password, displayName = "Chandu" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("quest.auth="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

        var me = await (await client.GetAsync("/api/users/me")).Json();
        Assert.Equal("Chandu", me.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task Register_without_the_csrf_header_is_rejected()
    {
        var response = await ApiClient.Create(db.Factory, csrf: false).PostAsJsonAsync("/api/auth/register",
            new { email = ApiClient.NewEmail(), password = ApiClient.Password });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Register_rejects_short_passwords_and_duplicate_emails()
    {
        var client = ApiClient.Create(db.Factory);
        var email = ApiClient.NewEmail();

        var weak = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.True((await weak.Json()).GetProperty("errors").TryGetProperty("password", out _));

        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password })).EnsureSuccessStatusCode();
        var duplicate = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password });
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.True((await duplicate.Json()).GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Login_logout_and_lockout()
    {
        var email = ApiClient.NewEmail();
        (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", new { email, password = ApiClient.Password })).EnsureSuccessStatusCode();
        var client = ApiClient.Create(db.Factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiClient.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users/me")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);

        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong password!" })).StatusCode);
        }

        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong password!" })).StatusCode);
        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiClient.Password })).StatusCode);
    }

    [Fact]
    public async Task Unknown_email_gets_the_same_answer_as_a_wrong_password()
    {
        var response = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/login", new { email = ApiClient.NewEmail(), password = ApiClient.Password });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Incorrect email or password", (await response.Json()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Profile_can_be_updated()
    {
        var client = await ApiClient.SignedInAsync(db.Factory);

        var response = await client.PatchAsJsonAsync("/api/users/me", new { displayName = "Movie fan", country = "in" });

        var me = await response.Json();
        Assert.Equal("Movie fan", me.GetProperty("displayName").GetString());
        Assert.Equal("IN", me.GetProperty("country").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsJsonAsync("/api/users/me", new { country = "GB" })).StatusCode);
    }
}
