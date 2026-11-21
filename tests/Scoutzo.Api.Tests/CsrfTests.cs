using System.Net;

namespace Scoutzo.Api.Tests;

public class CsrfTests(ScoutzoApiFactory factory) : IClassFixture<ScoutzoApiFactory>
{
    [Fact]
    public async Task State_changing_api_requests_without_the_csrf_header_are_rejected()
    {
        var response = await factory.CreateClient().PostAsync("/api/collections", new StringContent("{}"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Reads_do_not_need_the_csrf_header()
    {
        var response = await factory.CreateClient().GetAsync("/api/markets");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
