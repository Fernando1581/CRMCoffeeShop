using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class ProductsController(IProductService service) : ControllerBase
{
    [HttpGet("manager/products")]
    public async Task<IActionResult> GetAll([FromQuery] bool archived = false) =>
        Ok(await service.GetAllAsync(archived));

    [HttpPost("manager/products")]
    public async Task<IActionResult> Create([FromBody] ProductRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await service.CreateAsync(request)); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("manager/products/{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProductRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.UpdateAsync(id, request) is { } p ? Ok(p) : NotFound(); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/products/{id:int}/archive")]
    public async Task<IActionResult> Archive(int id, [FromBody] ArchiveRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await service.ArchiveAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/products/{id:int}/restore")]
    public async Task<IActionResult> Restore(int id, [FromBody] RestoreRequest request)
    {
        try { return await service.RestoreAsync(id, request.Reason) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}