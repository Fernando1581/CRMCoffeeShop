using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Threading.Tasks;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
[RequireFeature(SubscriptionFeatureKeys.BranchManagement)]
public sealed class StoreBranchesController(IStoreBranchService service) : ControllerBase
{
    [HttpGet("admin/physical-branches")]
    public async Task<IActionResult> GetAll()
    {
        try { return Ok(await service.GetAllAsync()); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("admin/physical-branches")]
    public async Task<IActionResult> Save([FromBody] StoreBranchSaveRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await service.SaveAsync(request)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}
