using CloudVault.Application.Storage;
using CloudVault.Application.Trash.Interfaces;
using CloudVault.Infrastructure.Services;
using CloudVault.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CloudVault.Infrastructure.BackgroundJobs;

internal sealed partial class MaintenanceBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IFileStorage _fileStorage;
    private readonly MaintenanceOptions _maintenanceOptions;
    private readonly StorageOptions _storageOptions;
    private readonly ILogger<MaintenanceBackgroundService> _logger;

    public MaintenanceBackgroundService(
        IServiceScopeFactory scopeFactory,
        IFileStorage fileStorage,
        IOptions<MaintenanceOptions> maintenanceOptions,
        IOptions<StorageOptions> storageOptions,
        ILogger<MaintenanceBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _fileStorage = fileStorage;
        _maintenanceOptions = maintenanceOptions.Value;
        _storageOptions = storageOptions.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_maintenanceOptions.Enabled)
        {
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, _maintenanceOptions.CleanupIntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var trashService = scope.ServiceProvider.GetRequiredService<ITrashService>();
                await trashService.CleanupExpiredTrashAsync(stoppingToken);

                var tempRetention = TimeSpan.FromHours(Math.Max(1, _storageOptions.TempFileRetentionHours));
                await _fileStorage.CleanupOrphanedTempFilesAsync(tempRetention, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogMaintenanceFailed(_logger, ex);
            }
        }
    }

    [LoggerMessage(EventId = 6001, Level = LogLevel.Error, Message = "Periodic maintenance cleanup failed.")]
    private static partial void LogMaintenanceFailed(ILogger logger, Exception exception);
}
