using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class CustomerSupportController(ISupportTicketService service) : ControllerBase
{
    [HttpGet("manager/customer-support")]
    public async Task<IActionResult> GetAll([FromQuery] bool archived = false) =>
        Ok(await service.GetAllAsync(archived));

    [HttpPost("manager/customer-support")]
    public async Task<IActionResult> Create([FromBody] SupportTicketRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await service.CreateAsync(request)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("manager/customer-support/{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] SupportTicketRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.UpdateAsync(id, request) is { } t ? Ok(t) : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("manager/customer-support/{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id)
    {
        try { return await service.ResolveAsync(id) is { } t ? Ok(t) : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/customer-support/{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, [FromBody] ArchiveRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.ArchiveAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/customer-support/{id:int}/restore")]
    public async Task<IActionResult> Restore(int id, [FromBody] RestoreRequest request)
    {
        try { return await service.RestoreAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}