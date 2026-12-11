using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class PaymentsController(IPaymentService service) : ControllerBase
{
    [HttpGet("manager/payments")]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search = null,
        [FromQuery] string? method = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        return Ok(await service.GetAllAsync(search, method, fromDate, toDate));
    }

    [HttpGet("manager/payments/{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var payment = await service.GetByIdAsync(id);
        return payment is null ? NotFound() : Ok(payment);
    }

    [HttpGet("manager/payments/customer/{customerId:int}")]
    public async Task<IActionResult> GetByCustomer(int customerId)
    {
        var history = await service.GetCustomerHistoryAsync(customerId);
        return history is null ? NotFound() : Ok(history);
    }

    [HttpPut("manager/payments/{id:int}/correct")]
    public async Task<IActionResult> Correct(int id, [FromBody] PaymentCorrectionRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var updated = await service.CorrectPaymentAsync(id, request);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/payments/{id:int}/void")]
    public async Task<IActionResult> Void(int id, [FromBody] PaymentVoidRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try
        {
            var voided = await service.VoidPaymentAsync(id, request);
            return voided is null ? NotFound() : Ok(voided);
        }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    // Permanent deletion is strictly disallowed for audit preservation
    [HttpDelete("manager/payments/{id:int}")]
    public IActionResult Delete(int id)
    {
        return StatusCode(405, new { message = "Payment records cannot be permanently deleted. Use Void with an audit reason instead." });
    }
}