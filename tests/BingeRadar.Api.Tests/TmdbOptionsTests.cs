using BingeRadar.Modules.Ingestion.Infrastructure.Tmdb;

namespace BingeRadar.Api.Tests;

public class TmdbOptionsTests
{
    private const string V3Key = "0123456789abcdef0123456789abcdef";
    private const string V4Token = "eyJhbGciOiJIUzI1NiJ9.payload.signature";

    [Fact]
    public void A_v4_read_token_is_sent_as_a_bearer_token()
    {
        var options = new TmdbOptions { ReadAccessToken = V4Token, ApiKey = V3Key };

        Assert.Equal(V4Token, options.BearerToken);
        Assert.Null(options.V3ApiKey);
        Assert.True(options.IsConfigured);
    }

    [Fact]
    public void A_v3_key_saved_as_the_read_token_is_used_as_an_api_key()
    {
        var options = new TmdbOptions { ReadAccessToken = V3Key };

        Assert.Null(options.BearerToken);
        Assert.Equal(V3Key, options.V3ApiKey);
    }

    [Fact]
    public void Nothing_configured_means_not_configured()
    {
        Assert.False(new TmdbOptions { ReadAccessToken = " " }.IsConfigured);
    }
}
