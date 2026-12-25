using System.Net;

namespace CloudVault.IntegrationTests.Api;

[Collection(CloudVaultApiCollection.Name)]
public sealed class HealthEndpointTests
{
    private readonly CloudVaultApiFactory _factory;

    public HealthEndpointTests(CloudVaultApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_Endpoint_Should_Return_Ok_Healthy()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/health");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body);
    }

    [Fact]
    public async Task Swagger_Json_Should_Be_Available_In_Development()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");
        var content = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("CloudVault API", content, StringComparison.Ordinal);
        Assert.Contains("Bearer", content, StringComparison.Ordinal);
    }
}
