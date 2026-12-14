using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class SystemSettingsController(ISystemSettingsService settingsService) : ControllerBase
{
    [HttpGet("system/settings")]
    public async Task<IActionResult> GetAll() => Ok(await settingsService.GetAllAsync());

    [HttpPost("system/settings")]
    public async Task<IActionResult> Save([FromBody] SystemSetting setting)
    {
        try
        {
            var updated = await settingsService.UpdateValueAsync(setting.SystemSettingId, setting.SettingValue);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}