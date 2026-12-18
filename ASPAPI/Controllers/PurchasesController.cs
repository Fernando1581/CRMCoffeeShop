using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class PurchasesController(IPurchaseService service) : ControllerBase
{
    [HttpGet("manager/purchases")]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool archived = false,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        try { return Ok(await service.GetAllAsync(archived, fromDate, toDate)); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpGet("manager/purchases/{id:int}")]
    public async Task<IActionResult> GetById(int id) =>
        await service.GetAsync(id) is { } p ? Ok(p) : NotFound();

    [HttpPost("staff/purchases")]
    public async Task<IActionResult> Create([FromBody] PurchaseRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await service.CreateAsync(request)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("manager/purchases/{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] PurchaseRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.UpdateAsync(id, request) is { } p ? Ok(p) : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/purchases/{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, [FromBody] ArchiveRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.ArchiveAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/purchases/{id:int}/restore")]
    public async Task<IActionResult> Restore(int id, [FromBody] RestoreRequest request)
    {
        try { return await service.RestoreAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}