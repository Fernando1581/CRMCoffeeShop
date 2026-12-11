using System;
using System.Threading;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CRMCoffeeShop.api.Services;

public class CloudBackupBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CloudBackupBackgroundService> _logger;

    public static SyncStatusDto LastAutoBackupStatus { get; set; } = new()
    {
        TenantCode = "ALL",
        IsCloudReachable = false,
        Message = "Initial automatic cloud backup starting..."
    };

    public CloudBackupBackgroundService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<CloudBackupBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait 8 seconds so DatabaseInitializer & LocalDatabaseSeeder finish first
        await Task.Delay(TimeSpan.FromSeconds(8), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var enabled = _configuration.GetValue<bool>("CloudBackup:Enabled", true);
            var intervalMinutes = Math.Max(1, _configuration.GetValue<int>("CloudBackup:IntervalMinutes", 2));

            if (enabled)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var syncService = scope.ServiceProvider.GetRequiredService<ICloudSyncService>();

                    _logger.LogInformation("Running automatic cloud backup to MonsterASP...");
                    var result = await syncService.RunScheduledBackupAsync();
                    LastAutoBackupStatus = result;
                    _logger.LogInformation("Automatic cloud backup result: {Message}", result.Message);
                }
                catch (Exception ex)
                {
                    LastAutoBackupStatus = new SyncStatusDto
                    {
                        TenantCode = "ALL",
                        IsCloudReachable = false,
                        Message = $"Auto-backup offline/retrying: {ex.Message}"
                    };
                    _logger.LogWarning(ex, "Automatic cloud backup failed; local data remains safe.");
                }
            }

            await Task.Delay(TimeSpan.FromMinutes(intervalMinutes), stoppingToken);
        }
    }
}