using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BingeRadar.BuildingBlocks.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace BingeRadar.Api.Tests;

public class MarketsEndpointTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Markets_come_from_configuration()
    {
        var response = await factory.CreateClient().GetAsync("/api/markets");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var markets = (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
        Assert.Equal(["US", "IN"], markets.Select(m => m.GetProperty("country").GetString()));
        Assert.Contains("te", markets[1].GetProperty("languages").EnumerateArray().Select(l => l.GetString()));
        Assert.True(markets[0].TryGetProperty("name", out _));
    }
}

public class AdminKeyEndpointFilterTests
{
    [Theory]
    [InlineData(null, null, StatusCodes.Status403Forbidden)]
    [InlineData("", "anything", StatusCodes.Status403Forbidden)]
    [InlineData("secret", null, StatusCodes.Status401Unauthorized)]
    [InlineData("secret", "wrong", StatusCodes.Status401Unauthorized)]
    [InlineData("secret", "secret", StatusCodes.Status200OK)]
    public async Task Checks_the_admin_key(string? configuredKey, string? headerValue, int expectedStatus)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [AdminKeyEndpointFilter.ConfigKey] = configuredKey })
            .Build();
        var httpContext = new DefaultHttpContext();
        if (headerValue is not null)
        {
            httpContext.Request.Headers[AdminKeyEndpointFilter.HeaderName] = headerValue;
        }

        var filter = new AdminKeyEndpointFilter(configuration);
        var result = await filter.InvokeAsync(
            EndpointFilterInvocationContext.Create(httpContext),
            _ => ValueTask.FromResult<object?>(TypedResults.Ok()));

        var statusCode = Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode;
        Assert.Equal(expectedStatus, statusCode);
    }

    [Fact]
    public void Demo_user_is_stable()
    {
        Assert.Equal(DemoCurrentUser.DemoUserId, new DemoCurrentUser().UserId);
    }
}
