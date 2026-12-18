using System;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public sealed class AuditLogsController(ITenantContextProvider tenantProvider) : ControllerBase
{
    [HttpGet("admin/audit-logs")]
    public async Task<IActionResult> GetTenantAuditLogs([FromQuery] int take = 500)
    {
        if (!tenantProvider.IsAuthenticated || tenantProvider.CurrentRole is not ("Admin" or "Super Admin"))
            return Forbid();

        take = Math.Clamp(take, 1, 1000);
        using var db = tenantProvider.CreateActiveDbContext();
        var rows = await db.AuditLogs.AsNoTracking()
            .OrderByDescending(x => x.PerformedAt)
            .Take(take)
            .Select(x => new
            {
                x.AuditLogId,
                x.EntityType,
                x.EntityId,
                x.EntityName,
                x.Action,
                x.Reason,
                x.PerformedBy,
                x.ActorRole,
                x.PerformedAt
            })
            .ToListAsync();

        return Ok(rows);
    }
}
