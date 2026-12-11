using System;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class FunctionRoomsController(ITenantContextProvider tenantProvider) : ControllerBase
{
    [HttpGet("admin/rooms")]
    public async Task<IActionResult> GetAll()
    {
        using var db = tenantProvider.CreateLocalDbContext();
        return Ok(await db.FunctionRooms.AsNoTracking().Where(r => !r.IsArchived).ToListAsync());
    }

    [HttpPost("admin/rooms")]
    public async Task<IActionResult> Save([FromBody] FunctionRoom room)
    {
        using var db = tenantProvider.CreateLocalDbContext();
        room.UpdatedAt = DateTime.UtcNow;
        room.IsSynced = false;

        if (room.FunctionRoomId == 0) db.FunctionRooms.Add(room);
        else db.FunctionRooms.Update(room);

        await db.SaveChangesAsync();
        return Ok(room);
    }
}