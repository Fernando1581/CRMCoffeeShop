using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class BranchesController(IBranchService branchService, ITenantContextProvider tenantProvider) : ControllerBase
{
    private void EnsureAdminAccess()
    {
        if (tenantProvider.CurrentRole is not ("Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only tenant administrators can manage branches.");
    }
    [HttpGet("system/branches")]
    public async Task<IActionResult> GetAll()
    {
        try
        {
            EnsureAdminAccess();
            return Ok(await branchService.GetAllAsync());
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
    }

    [HttpPost("system/branches")]
    public async Task<IActionResult> Save([FromBody] Company branch)
    {
        try
        {
            EnsureAdminAccess();
            return Ok(await branchService.SaveAsync(branch));
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}