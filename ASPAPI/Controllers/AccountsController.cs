using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Controllers;

public class AccountCreateRequest
{
    [Required, MaxLength(100)] public string Username { get; set; } = string.Empty;
    [Required, MaxLength(150)] public string FullName { get; set; } = string.Empty;
    [Required, MinLength(6)] public string Password { get; set; } = string.Empty;
    [Required] public string Role { get; set; } = string.Empty;
    public string? TenantCode { get; set; }
}

public class AccountUpdateRequest
{
    [Required, MaxLength(150)] public string FullName { get; set; } = string.Empty;
    [Required] public string Role { get; set; } = string.Empty;
    public string? TenantCode { get; set; }
    public string? NewPassword { get; set; } // Optional on edit; hashed if provided
    public bool IsActive { get; set; } = true;
}

public class ResetPasswordRequest
{
    [Required, MinLength(6)] public string NewPassword { get; set; } = string.Empty;
}

[ApiController]
public class AccountsController(
    MasterCrmDBContext masterDb,
    ITenantContextProvider tenantProvider) : ControllerBase
{
    // Returns safe DTO without PasswordHash
    private static object ToSafeDto(AppUser u) => new
    {
        u.AppUserId,
        u.Username,
        u.FullName,
        u.Role,
        u.TenantCode,
        u.IsActive
    };

    [HttpGet("system/accounts")]
    public async Task<IActionResult> GetAccounts()
    {
        if (!tenantProvider.IsAuthenticated) return Unauthorized();

        var query = masterDb.AppUsers.AsNoTracking().Where(u => !u.IsArchived);

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            // Super Admin manages Admin accounts across all tenants only
            var admins = await query.Where(u => u.Role == "Admin").OrderBy(u => u.TenantCode).ToListAsync();
            return Ok(admins.Select(ToSafeDto));
        }

        if (tenantProvider.CurrentRole == "Admin")
        {
            // Admin sees ONLY Staff and Manager accounts inside their own assigned tenant
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            var staffAndManagers = await query
                .Where(u => u.TenantCode == myTenant && (u.Role == "Manager" || u.Role == "Staff"))
                .OrderBy(u => u.Role)
                .ToListAsync();
            return Ok(staffAndManagers.Select(ToSafeDto));
        }

        return StatusCode(403, new { message = "Managers and Staff cannot access Account Management." });
    }

    [HttpPost("system/accounts")]
    public async Task<IActionResult> CreateAccount([FromBody] AccountCreateRequest req)
    {
        if (!tenantProvider.IsAuthenticated) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest(ModelState);

        if (await masterDb.AppUsers.AnyAsync(u => u.Username == req.Username.Trim() && !u.IsArchived))
            return BadRequest(new { message = "Username already exists." });

        string? assignedTenant;
        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (req.Role != "Admin")
                return StatusCode(403, new { message = "Super Admin can only create Admin accounts in Account Management." });
            assignedTenant = TenantContextProvider.NormalizeTenant(req.TenantCode);
        }
        else if (tenantProvider.CurrentRole == "Admin")
        {
            if (req.Role is not ("Manager" or "Staff"))
                return StatusCode(403, new { message = "Admins can only create Manager or Staff accounts." });
            // Ignore any frontend-supplied tenant and enforce Admin's own tenant
            assignedTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
        }
        else
        {
            return StatusCode(403, new { message = "Unauthorized role." });
        }

        var user = new AppUser
        {
            Username = req.Username.Trim(),
            FullName = req.FullName.Trim(),
            PasswordHash = PasswordHasher.HashPassword(req.Password),
            Role = req.Role,
            TenantCode = assignedTenant,
            IsActive = true,
            UpdatedAt = DateTime.UtcNow
        };

        masterDb.AppUsers.Add(user);
        await masterDb.SaveChangesAsync();
        return Ok(ToSafeDto(user));
    }

    [HttpPut("system/accounts/{id:int}")]
    public async Task<IActionResult> UpdateAccount(int id, [FromBody] AccountUpdateRequest req)
    {
        if (!tenantProvider.IsAuthenticated) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var target = await masterDb.AppUsers.FirstOrDefaultAsync(u => u.AppUserId == id && !u.IsArchived);
        if (target is null) return NotFound();

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (target.Role != "Admin" || req.Role != "Admin")
                return StatusCode(403, new { message = "Super Admin can only edit Admin accounts here." });
            target.TenantCode = TenantContextProvider.NormalizeTenant(req.TenantCode);
        }
        else if (tenantProvider.CurrentRole == "Admin")
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            if (target.TenantCode != myTenant || target.Role is not ("Manager" or "Staff"))
                return StatusCode(403, new { message = "Cross-tenant or privileged account modification blocked." });
            if (req.Role is not ("Manager" or "Staff"))
                return StatusCode(403, new { message = "Admins can only assign Manager or Staff roles." });
            target.TenantCode = myTenant;
        }
        else
        {
            return StatusCode(403, new { message = "Unauthorized role." });
        }

        target.FullName = req.FullName.Trim();
        target.Role = req.Role;
        target.IsActive = req.IsActive;
        if (!string.IsNullOrWhiteSpace(req.NewPassword))
            target.PasswordHash = PasswordHasher.HashPassword(req.NewPassword);
        target.UpdatedAt = DateTime.UtcNow;

        await masterDb.SaveChangesAsync();
        return Ok(ToSafeDto(target));
    }

    [HttpPost("system/accounts/{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest req)
    {
        if (!tenantProvider.IsAuthenticated) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var target = await masterDb.AppUsers.FirstOrDefaultAsync(u => u.AppUserId == id && !u.IsArchived);
        if (target is null) return NotFound();

        if (tenantProvider.CurrentRole == "Super Admin" && target.Role != "Admin")
            return StatusCode(403, new { message = "Super Admin resets Admin passwords only." });

        if (tenantProvider.CurrentRole == "Admin")
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            if (target.TenantCode != myTenant || target.Role is not ("Manager" or "Staff"))
                return StatusCode(403, new { message = "Cannot reset password outside your tenant." });
        }

        target.PasswordHash = PasswordHasher.HashPassword(req.NewPassword);
        target.UpdatedAt = DateTime.UtcNow;
        await masterDb.SaveChangesAsync();
        return Ok(new { message = "Password updated securely." });
    }

    [HttpDelete("system/accounts/{id:int}")]
    public async Task<IActionResult> DeleteAccount(int id)
    {
        if (!tenantProvider.IsAuthenticated) return Unauthorized();

        var target = await masterDb.AppUsers.FirstOrDefaultAsync(u => u.AppUserId == id && !u.IsArchived);
        if (target is null) return NotFound();

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (target.Role != "Admin")
                return StatusCode(403, new { message = "Super Admin can only delete Admin accounts here." });
        }
        else if (tenantProvider.CurrentRole == "Admin")
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            if (target.TenantCode != myTenant || target.Role is not ("Manager" or "Staff"))
                return StatusCode(403, new { message = "Cannot delete accounts belonging to another tenant." });
        }
        else
        {
            return StatusCode(403, new { message = "Unauthorized role." });
        }

        target.IsArchived = true;
        target.IsActive = false;
        target.ArchivedAt = DateTime.UtcNow;
        target.ArchiveReason = $"Deleted by {tenantProvider.CurrentActor} ({tenantProvider.CurrentRole})";
        await masterDb.SaveChangesAsync();
        return Ok();
    }
}