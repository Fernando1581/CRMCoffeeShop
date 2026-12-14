using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
[RequireFeature(SubscriptionFeatureKeys.FunctionRooms)]
public class FunctionRoomsController(IFunctionRoomService roomService) : ControllerBase
{
    [HttpGet("admin/rooms")]
    public async Task<IActionResult> GetAll() => Ok(await roomService.GetAllAsync());

    [HttpPost("admin/rooms")]
    public async Task<IActionResult> Save([FromBody] FunctionRoom room)
    {
        try { return Ok(await roomService.SaveAsync(room)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}