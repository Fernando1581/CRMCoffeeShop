using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class AccountsController(IAccountService accountService) : ControllerBase
{
    [HttpGet("system/accounts")]
    public async Task<IActionResult> GetAccounts()
    {
        try { return Ok(await accountService.GetAccountsAsync()); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
    }

    [HttpPost("system/accounts")]
    public async Task<IActionResult> CreateAccount([FromBody] AccountCreateRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await accountService.CreateAccountAsync(req)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("system/accounts/{id:int}")]
    public async Task<IActionResult> UpdateAccount(int id, [FromBody] AccountUpdateRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return await accountService.UpdateAccountAsync(id, req) is { } acc ? Ok(acc) : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("system/accounts/{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            return await accountService.ResetPasswordAsync(id, req)
                ? Ok(new { message = "Password updated securely." })
                : NotFound();
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("system/accounts/{id:int}")]
    public async Task<IActionResult> DeleteAccount(int id)
    {
        try { return await accountService.DeleteAccountAsync(id) ? Ok() : NotFound(); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
    }
}