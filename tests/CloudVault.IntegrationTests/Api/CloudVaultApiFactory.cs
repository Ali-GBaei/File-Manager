using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CloudVault.IntegrationTests.Api;

[CollectionDefinition(Name)]
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix", Justification = "xUnit collection fixture definition naming convention.")]
public sealed class CloudVaultApiCollection : ICollectionFixture<CloudVaultApiFactory>
{
    public const string Name = "CloudVaultApi";
}

public sealed class CloudVaultApiFactory : WebApplicationFactory<Program>
{
    public const string TestJwtSecret = "IntegrationTestsSuperSecretSigningKey_AtLeast32CharsLong!";

    public string TestStorageRoot { get; } = Path.Combine(
        Path.GetTempPath(),
        $"cloudvault-it-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "CloudVault",
                ["Jwt:Audience"] = "CloudVault.Client",
                ["Jwt:SecretKey"] = TestJwtSecret,
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "7",
                ["RateLimiting:AuthPermitLimit"] = "1000",
                ["Storage:Provider"] = "Local",
                ["Storage:RootPath"] = TestStorageRoot,
                ["Maintenance:Enabled"] = "false"
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing && Directory.Exists(TestStorageRoot))
        {
            try
            {
                Directory.Delete(TestStorageRoot, recursive: true);
            }
            catch (IOException)
            {
                // Ignore transient file locks during test teardown.
            }
        }
    }
}
