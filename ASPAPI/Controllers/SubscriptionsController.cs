using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

public class ClientAuditLogRequest
{
    public string EntityType { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public string EntityName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

[ApiController]
public class SubscriptionsController(
    ISubscriptionService subscriptionService,
    ITenantContextProvider tenantProvider) : ControllerBase
{
    [HttpGet("auth/subscription")]
    public async Task<IActionResult> GetMySubscription()
    {
        if (tenantProvider.CurrentRole == "Super Admin")
        {
            return Ok(new TenantSubscriptionDto
            {
                TenantCode = "ALL",
                TenantName = "Platform Super Admin",
                PlanCode = "PLATFORM",
                PlanName = "Platform Owner",
                Status = "Active",
                EffectiveStatus = "Active",
                IsValid = true,
                StartDate = DateTime.UtcNow.AddYears(-1),
                EndDate = DateTime.UtcNow.AddYears(10)
            });
        }

        return Ok(await subscriptionService.GetTenantSubscriptionAsync(tenantProvider.CurrentTenant));
    }

    [HttpGet("system/subscriptions/features")]
    public IActionResult GetFeatureCatalog() => Ok(subscriptionService.GetFeatureCatalog());

    [HttpGet("system/subscriptions/plans")]
    public async Task<IActionResult> GetPlans() => Ok(await subscriptionService.GetPlansAsync());

    [HttpPost("system/subscriptions/plans")]
    public async Task<IActionResult> CreatePlan([FromBody] SubscriptionPlanSaveRequest req)
    {
        try { return Ok(await subscriptionService.SavePlanAsync(req)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.InnerException?.Message ?? ex.Message }); }
    }

    [HttpPut("system/subscriptions/plans/{id:int}")]
    public async Task<IActionResult> UpdatePlan(int id, [FromBody] SubscriptionPlanSaveRequest req)
    {
        try { return Ok(await subscriptionService.SavePlanAsync(req, id)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.InnerException?.Message ?? ex.Message }); }
    }

    [HttpGet("system/subscriptions/tenants")]
    public async Task<IActionResult> GetTenantSubscriptions()
    {
        try { return Ok(await subscriptionService.GetAllTenantSubscriptionsAsync()); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
    }

    [HttpPost("system/subscriptions/tenants")]
    public async Task<IActionResult> AssignTenantSubscription([FromBody] AssignTenantSubscriptionRequest req)
    {
        try { return Ok(await subscriptionService.AssignTenantSubscriptionAsync(req)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.InnerException?.Message ?? ex.Message }); }
    }

    // Audit logging MUST come from an authenticated caller. No anonymous fallback.
    [HttpPost("audit/log")]
    [Authorize]
    public async Task<IActionResult> LogTenantAudit([FromBody] ClientAuditLogRequest req)
    {
        // Reject unauthenticated / un-attributed callers outright.
        if (string.IsNullOrWhiteSpace(tenantProvider.CurrentTenant)
            || string.IsNullOrWhiteSpace(tenantProvider.CurrentActor)
            || string.IsNullOrWhiteSpace(tenantProvider.CurrentRole))
        {
            return Unauthorized(new { message = "Authentication is required to write audit entries." });
        }

        try
        {
            var entry = new AuditLog
            {
                TenantCode = tenantProvider.CurrentTenant,
                EntityType = string.IsNullOrWhiteSpace(req.EntityType) ? "Promotion" : req.EntityType.Trim(),
                EntityId = req.EntityId,
                EntityName = req.EntityName?.Trim() ?? string.Empty,
                Action = string.IsNullOrWhiteSpace(req.Action) ? "Dispatched" : req.Action.Trim(),
                Reason = req.Reason?.Trim() ?? string.Empty,
                PerformedBy = tenantProvider.CurrentActor,
                ActorRole = tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow,
                SyncId = Guid.NewGuid()
            };

            // Use the tenant context provider — not a hand-built DbContext via regex.
            using var tenantDb = tenantProvider.CreateActiveDbContext();
            tenantDb.AuditLogs.Add(entry);
            await tenantDb.SaveChangesAsync();

            return Ok(new { message = "Audit logged." });
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.InnerException?.Message ?? ex.Message });
        }
    }
}