using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
[RequireFeature(SubscriptionFeatureKeys.BranchManagement)]
public class BranchesController(IBranchService branchService) : ControllerBase
{
    [HttpGet("system/branches")]
    public async Task<IActionResult> GetAll() => Ok(await branchService.GetAllAsync());

    [HttpPost("system/branches")]
    public async Task<IActionResult> Save([FromBody] Company branch)
    {
        try { return Ok(await branchService.SaveAsync(branch)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}