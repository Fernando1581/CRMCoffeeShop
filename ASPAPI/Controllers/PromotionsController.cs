using System;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class PromotionsController(ITenantContextProvider tenantProvider) : ControllerBase
{
    [HttpGet("admin/promotions")]
    public async Task<IActionResult> GetAll()
    {
        using var db = tenantProvider.CreateLocalDbContext();
        return Ok(await db.Promotions.AsNoTracking().Where(p => !p.IsArchived).ToListAsync());
    }

    [HttpPost("admin/promotions")]
    public async Task<IActionResult> Save([FromBody] Promotion promo)
    {
        using var db = tenantProvider.CreateLocalDbContext();
        promo.UpdatedAt = DateTime.UtcNow;
        promo.IsSynced = false;

        if (promo.PromotionId == 0) db.Promotions.Add(promo);
        else db.Promotions.Update(promo);

        await db.SaveChangesAsync();
        return Ok(promo);
    }
}