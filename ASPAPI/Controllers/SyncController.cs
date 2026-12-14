using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
[Route("system/sync")]
public class SyncController : ControllerBase
{
    private readonly ICloudSyncService _syncService;
    private readonly ITenantContextProvider _tenantProvider;

    public SyncController(ICloudSyncService syncService, ITenantContextProvider tenantProvider)
    {
        _syncService = syncService;
        _tenantProvider = tenantProvider;
    }

    [HttpGet("status")]
    public async Task<ActionResult<SyncStatusDto>> GetStatus([FromQuery] string? tenantCode = null)
    {
        try
        {
            if (CloudBackupBackgroundService.LastAutoBackupStatus.LastSyncTime.HasValue)
                return Ok(CloudBackupBackgroundService.LastAutoBackupStatus);

            var status = await _syncService.GetSyncStatusAsync(tenantCode);
            return Ok(status);
        }
        catch (Exception ex)
        {
            return Ok(new SyncStatusDto
            {
                TenantCode = tenantCode ?? "TenantA",
                IsCloudReachable = false,
                Message = $"Sync status check failed: {ex.Message}"
            });
        }
    }

    [HttpPost("run")]
    [RequireFeature(SubscriptionFeatureKeys.CloudSync)]
    public async Task<ActionResult<SyncStatusDto>> RunSync([FromQuery] string? tenantCode = null)
    {
        try
        {
            var result = (_tenantProvider.CurrentRole == "Super Admin" && string.IsNullOrWhiteSpace(tenantCode))
                ? await _syncService.SyncFullSystemToCloudAsync()
                : await _syncService.SyncTenantToCloudAsync(tenantCode);

            CloudBackupBackgroundService.LastAutoBackupStatus = result;
            return Ok(result);
        }
        catch (Exception ex)
        {
            return Ok(new SyncStatusDto
            {
                TenantCode = tenantCode ?? "ALL",
                IsCloudReachable = false,
                Message = $"Cloud sync error: {ex.Message}"
            });
        }
    }

    [HttpPost("run-all")]
    [RequireFeature(SubscriptionFeatureKeys.CloudSync)]
    public async Task<ActionResult<List<SyncStatusDto>>> RunSyncAll()
    {
        try
        {
            var results = await _syncService.SyncAllTenantsToCloudAsync();
            return Ok(results);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = $"Global cloud sync error: {ex.Message}" });
        }
    }
}