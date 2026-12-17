using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers;

[ApiController]
public class EmailCampaignsController : ControllerBase
{
    private readonly IEmailCampaignService _service;

    public EmailCampaignsController(IEmailCampaignService service)
    {
        _service = service;
    }

    [HttpGet("manager/email-campaigns")]
    public async Task<IActionResult> GetAll() => Ok(await _service.GetCampaignsAsync());

    [HttpGet("manager/email-campaigns/recipients/preview")]
    public async Task<IActionResult> PreviewRecipients([FromQuery] string segment = "All")
    {
        try { return Ok(await _service.PreviewRecipientsAsync(segment)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/email-campaigns")]
    public async Task<IActionResult> Create([FromBody] EmailCampaignRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await _service.CreateCampaignAsync(request)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPut("manager/email-campaigns/{id:int}")]
    public async Task<IActionResult> UpdateDraft(int id, [FromBody] EmailCampaignRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        try { return Ok(await _service.UpdateDraftCampaignAsync(id, request)); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/email-campaigns/{id:int}/send")]
    public async Task<IActionResult> Send(int id)
    {
        try { await _service.SendCampaignAsync(id); return Ok(new { message = "Campaign sent." }); }
        catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpPost("manager/email-campaigns/{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        try { return await _service.CancelCampaignAsync(id) ? Ok(new { message = "Cancelled." }) : NotFound(); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }

    [HttpDelete("manager/email-campaigns/{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        try { return await _service.DeleteCampaignAsync(id) ? Ok() : NotFound(); }
        catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
    }
}