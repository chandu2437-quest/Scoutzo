using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace BingeRadar.Api.Tests.Database;

/// <summary>A browser-like client: keeps cookies and sends the CSRF header like the web app does.</summary>
internal static class ApiClient
{
    public const string Password = "correct horse battery";

    public static HttpClient Create(WebApplicationFactory<Program> factory, bool csrf = true)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });
        if (csrf)
        {
            client.DefaultRequestHeaders.Add("X-Quest-Csrf", "1");
        }

        return client;
    }

    public static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    /// <summary>Registers a fresh account (signed in afterwards) and returns the client.</summary>
    public static async Task<HttpClient> SignedInAsync(WebApplicationFactory<Program> factory, string? name = null)
    {
        var client = Create(factory);
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = NewEmail(), password = Password, displayName = name });
        response.EnsureSuccessStatusCode();
        return client;
    }

    public static async Task<JsonElement> Json(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();
}
