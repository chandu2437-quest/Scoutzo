using System.Net;
using System.Net.Http.Json;

namespace Scoutzo.Api.Tests.Database;

[Collection(SqlServerCollection.Name)]
public class AuthTests(SqlServerFixture db)
{
    [Fact]
    public async Task Register_signs_in_with_an_http_only_cookie()
    {
        var client = ApiClient.Create(db.Factory);

        var response = await client.PostAsJsonAsync("/api/auth/register",
            ApiClient.Account(ApiClient.NewEmail(), firstName: "Chandu", lastName: "Reddy"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("scoutzo.auth="));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);

        var me = await (await client.GetAsync("/api/users/me")).Json();
        Assert.Equal("Chandu", me.GetProperty("displayName").GetString());
        Assert.Equal("Chandu", me.GetProperty("firstName").GetString());
        Assert.Equal("Reddy", me.GetProperty("lastName").GetString());
    }

    [Fact]
    public async Task Register_without_the_csrf_header_is_rejected()
    {
        var response = await ApiClient.Create(db.Factory, csrf: false).PostAsJsonAsync("/api/auth/register",
            ApiClient.Account(ApiClient.NewEmail()));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Register_rejects_short_passwords_and_duplicate_emails()
    {
        var client = ApiClient.Create(db.Factory);
        var email = ApiClient.NewEmail();

        var weak = await client.PostAsJsonAsync("/api/auth/register", ApiClient.Account(email, password: "short"));
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.True((await weak.Json()).GetProperty("errors").TryGetProperty("password", out _));

        (await client.PostAsJsonAsync("/api/auth/register", ApiClient.Account(email))).EnsureSuccessStatusCode();
        var duplicate = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", ApiClient.Account(email));
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.True((await duplicate.Json()).GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Register_requires_every_field_and_reports_them_together()
    {
        var response = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", new { firstName = "  ", lastName = "", email = "", password = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Json()).GetProperty("errors");
        Assert.Equal("Enter your first name.", errors.GetProperty("firstName")[0].GetString());
        Assert.Equal("Enter your last name.", errors.GetProperty("lastName")[0].GetString());
        Assert.Equal("Enter your email address.", errors.GetProperty("email")[0].GetString());
        Assert.Equal("Enter a password.", errors.GetProperty("password")[0].GetString());
    }

    [Theory]
    [InlineData("Short1!", "Use at least 8 characters.")]
    [InlineData("nouppercase1!", "Add an uppercase letter (A–Z).")]
    [InlineData("NoNumber!!", "Add a number (0–9).")]
    [InlineData("NoSpecial12", "Add a special character, like ! @ # or ?.")]
    public async Task Register_enforces_the_password_rules(string password, string message)
    {
        var response = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", ApiClient.Account(ApiClient.NewEmail(), password: password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(message, (await response.Json()).GetProperty("errors").GetProperty("password").EnumerateArray().Select(e => e.GetString()));
    }

    [Theory]
    [InlineData("no-at-sign.example.com")]
    [InlineData("name@localhost")]
    [InlineData("Name <name@example.com>")]
    [InlineData("a@b.com, c@d.com")]
    public async Task Register_rejects_malformed_emails(string email)
    {
        var response = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", ApiClient.Account(email));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.Json()).GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task Register_limits_name_length_and_trims_names()
    {
        var tooLong = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", ApiClient.Account(ApiClient.NewEmail(), firstName: new string('a', 51)));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.True((await tooLong.Json()).GetProperty("errors").TryGetProperty("firstName", out _));

        var client = ApiClient.Create(db.Factory);
        (await client.PostAsJsonAsync("/api/auth/register", ApiClient.Account(ApiClient.NewEmail(), firstName: "  Priya ", lastName: " Nair  "))).EnsureSuccessStatusCode();
        var me = await (await client.GetAsync("/api/users/me")).Json();
        Assert.Equal("Priya", me.GetProperty("firstName").GetString());
        Assert.Equal("Nair", me.GetProperty("lastName").GetString());
    }

    [Fact]
    public async Task Login_logout_and_lockout()
    {
        var email = ApiClient.NewEmail();
        (await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/register", ApiClient.Account(email))).EnsureSuccessStatusCode();
        var client = ApiClient.Create(db.Factory);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/login", ApiClient.Account(email))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/users/me")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);

        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong password!" })).StatusCode);
        }

        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong password!" })).StatusCode);
        Assert.Equal((HttpStatusCode)423, (await client.PostAsJsonAsync("/api/auth/login", ApiClient.Account(email))).StatusCode);
    }

    [Fact]
    public async Task Unknown_email_gets_the_same_answer_as_a_wrong_password()
    {
        var response = await ApiClient.Create(db.Factory).PostAsJsonAsync("/api/auth/login", ApiClient.Account(ApiClient.NewEmail()));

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
