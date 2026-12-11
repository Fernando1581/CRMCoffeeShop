using System.Threading.Tasks;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class BranchesController(MasterCrmDBContext masterDb) : ControllerBase
{
    [HttpGet("system/branches")]
    public async Task<IActionResult> GetAll() =>
        Ok(await masterDb.Companies.AsNoTracking().ToListAsync());

    [HttpPost("system/branches")]
    public async Task<IActionResult> Save([FromBody] Company branch)
    {
        if (branch.CompanyId == 0) masterDb.Companies.Add(branch);
        else masterDb.Companies.Update(branch);

        await masterDb.SaveChangesAsync();
        return Ok(branch);
    }
}