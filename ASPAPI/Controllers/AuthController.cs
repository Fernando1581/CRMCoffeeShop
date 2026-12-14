using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class AuthController(IAuthService authService) : ControllerBase
{
    [HttpPost("auth/login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var session = await authService.LoginAsync(request);
            return session is null
                ? Unauthorized(new { message = "Invalid username or password." })
                : Ok(session);
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(403, new { message = ex.Message });
        }
    }
}