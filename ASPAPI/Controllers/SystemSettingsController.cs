using System;
using System.Threading.Tasks;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class SystemSettingsController(MasterCrmDBContext masterDb) : ControllerBase
{
    [HttpGet("system/settings")]
    public async Task<IActionResult> GetAll() =>
        Ok(await masterDb.SystemSettings.AsNoTracking().ToListAsync());

    [HttpPost("system/settings")]
    public async Task<IActionResult> Save([FromBody] SystemSetting setting)
    {
        var existing = await masterDb.SystemSettings.FindAsync(setting.SystemSettingId);
        if (existing is null) return NotFound();

        existing.SettingValue = setting.SettingValue;
        existing.UpdatedAt = DateTime.UtcNow;
        await masterDb.SaveChangesAsync();
        return Ok(existing);
    }
}

