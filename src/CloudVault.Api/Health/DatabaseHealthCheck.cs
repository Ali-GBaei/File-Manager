using CloudVault.Infrastructure.Persistence;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CloudVault.Api.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly CloudVaultDbContext _dbContext;

    public DatabaseHealthCheck(CloudVaultDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);

        return canConnect
            ? HealthCheckResult.Healthy("SQL Server database is reachable.")
            : HealthCheckResult.Unhealthy("SQL Server database is not reachable.");
    }
}
