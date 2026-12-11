using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.infrastructure.data;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

public class LoginRequest
{
    [Required] public string Username { get; set; } = string.Empty;
    [Required] public string Password { get; set; } = string.Empty;
}

[ApiController]
public class AuthController(MasterCrmDBContext masterDb, SessionTokenService tokenService) : ControllerBase
{
    [HttpPost("auth/login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var user = await masterDb.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == request.Username.Trim() && !u.IsArchived && u.IsActive);

        if (user is null || !PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Invalid username or password." });

        if (user.Role != "Super Admin" && string.IsNullOrWhiteSpace(user.TenantCode))
            return StatusCode(403, new { message = "Account is not assigned to a tenant. Contact Super Admin." });

        var payload = new AuthSessionPayload(
            user.AppUserId,
            user.Username,
            user.FullName,
            user.Role,
            user.TenantCode,
            DateTime.UtcNow.AddHours(12));

        var token = tokenService.CreateToken(payload);

        return Ok(new
        {
            token,
            userId = user.AppUserId,
            username = user.Username,
            fullName = user.FullName,
            role = user.Role,
            tenantCode = user.TenantCode
        });
    }
}