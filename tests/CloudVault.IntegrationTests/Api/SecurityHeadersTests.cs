using System.Net;

namespace CloudVault.IntegrationTests.Api;

[Collection(CloudVaultApiCollection.Name)]
public sealed class SecurityHeadersTests
{
    private readonly CloudVaultApiFactory _factory;

    public SecurityHeadersTests(CloudVaultApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Api_Responses_Should_Include_Hardened_Security_Headers()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
        Assert.Contains("DENY", response.Headers.GetValues("X-Frame-Options"));
        Assert.Contains("no-referrer", response.Headers.GetValues("Referrer-Policy"));
        Assert.Contains("none", response.Headers.GetValues("X-Permitted-Cross-Domain-Policies"));
        Assert.Contains("default-src 'none'", string.Join(";", response.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task Cors_Preflight_Should_Allow_Configured_Origin_And_Reject_Unknown_Origin()
    {
        using var client = _factory.CreateClient();

        using var allowedReq = new HttpRequestMessage(HttpMethod.Options, "/api/v1/files");
        allowedReq.Headers.Add("Origin", "http://localhost:5173");
        allowedReq.Headers.Add("Access-Control-Request-Method", "GET");

        var allowedRes = await client.SendAsync(allowedReq);
        Assert.True(allowedRes.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedOrigins));
        Assert.Contains("http://localhost:5173", allowedOrigins);

        using var deniedReq = new HttpRequestMessage(HttpMethod.Options, "/api/v1/files");
        deniedReq.Headers.Add("Origin", "https://evil.example.com");
        deniedReq.Headers.Add("Access-Control-Request-Method", "GET");

        var deniedRes = await client.SendAsync(deniedReq);
        Assert.False(deniedRes.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
