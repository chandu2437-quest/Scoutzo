using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Scoutzo.Api.Tests.Database;

/// <summary>A browser-like client: keeps cookies and sends the CSRF header like the web app does.</summary>
internal static class ApiClient
{
    public const string Password = "Correct horse 7!";

    public static HttpClient Create(WebApplicationFactory<Program> factory, bool csrf = true)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        if (csrf)
        {
            client.DefaultRequestHeaders.Add("X-Scoutzo-Csrf", "1");
        }

        return client;
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    /// <summary>A complete sign-up body (first name, last name, email, password).</summary>
    public static object Account(string email, string password = Password, string firstName = "Test", string lastName = "User") =>
        new { firstName, lastName, email, password };

    /// <summary>Registers a fresh account (signed in afterwards) and returns the client.</summary>
    public static async Task<HttpClient> SignedInAsync(WebApplicationFactory<Program> factory, string? name = null)
    {
        var client = Create(factory);
        var response = await client.PostAsJsonAsync("/api/auth/register", Account(NewEmail(), firstName: name ?? "Test"));
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static async Task<JsonElement> Json(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
