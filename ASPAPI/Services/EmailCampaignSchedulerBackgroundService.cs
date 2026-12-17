using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

/// <summary>
/// Dispatches campaigns explicitly scheduled by a manager. The SMTP sender still
/// enforces customer consent and requires a real provider configuration.
/// </summary>
public sealed class EmailCampaignSchedulerBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailCampaignSchedulerBackgroundService> _logger;

    public EmailCampaignSchedulerBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<EmailCampaignSchedulerBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try { await DispatchDueCampaignsAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { _logger.LogError(ex, "Scheduled email campaign scan failed."); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DispatchDueCampaignsAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var masterDb = scope.ServiceProvider.GetRequiredService<MasterCrmDBContext>();
        var tenantProvider = scope.ServiceProvider.GetRequiredService<ITenantContextProvider>();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailCampaignService>();
        var tenants = await masterDb.Companies.AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => c.CompanyCode)
            .ToListAsync(cancellationToken);

        foreach (var tenant in tenants)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                tenantProvider.IsAuthenticated = true;
                tenantProvider.CurrentTenant = tenant;
                tenantProvider.CurrentRole = "Manager";
                tenantProvider.CurrentActor = "EmailCampaignScheduler";

                using var tenantDb = tenantProvider.CreateActiveDbContext();
                var dueIds = await tenantDb.EmailCampaigns.AsNoTracking()
                    .Where(c => c.Status == "Scheduled" && c.ScheduledAt != null && c.ScheduledAt <= DateTime.UtcNow)
                    .OrderBy(c => c.ScheduledAt)
                    .Select(c => c.EmailCampaignId)
                    .ToListAsync(cancellationToken);

                foreach (var campaignId in dueIds)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try { await emailService.SendCampaignAsync(campaignId); }
                    catch (Exception ex) { _logger.LogError(ex, "Scheduled email campaign {CampaignId} failed for tenant {Tenant}.", campaignId, tenant); }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to process scheduled campaigns for tenant {Tenant}.", tenant);
            }
        }
    }
}
