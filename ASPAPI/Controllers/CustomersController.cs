using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class CustomersController(ICustomerService service) : ControllerBase
{
    [HttpGet("manager/customers")]
    public async Task<IActionResult> GetAll([FromQuery] bool archived = false) =>
        Ok(await service.GetAllAsync(archived));

    [HttpPost("staff/customers")]
    public async Task<IActionResult> Create([FromBody] CustomerRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await service.CreateAsync(request)); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("manager/customers/{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] CustomerRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.UpdateAsync(id, request) is { } c ? Ok(c) : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("staff/customers/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            return await service.DeleteCustomerAsync(id) ? Ok() : NotFound();
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (InvalidOperationException ex) { return Conflict(new { message = ex.Message }); }
    }

    [HttpPost("manager/customers/{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, [FromBody] ArchiveRequest request)
    {
        try { return await service.ArchiveAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/customers/{id:int}/restore")]
    public async Task<IActionResult> Restore(int id, [FromBody] RestoreRequest request)
    {
        try { return await service.RestoreAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}