using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers
{
    [ApiController]
    public class RetentionController : ControllerBase
    {
        private readonly IRetentionService _retentionService;

        public RetentionController(IRetentionService retentionService)
        {
            _retentionService = retentionService;
        }

        [HttpGet("manager/retention/customers")]
        public async Task<IActionResult> GetRetentionCustomers() =>
            Ok(await _retentionService.GetRetentionCustomersAsync());

        [HttpGet("manager/retention/catalog")]
        public async Task<IActionResult> GetRetentionCatalog() =>
            Ok(await _retentionService.GetRetentionCatalogAsync());

        [HttpGet("manager/retention/promotions")]
        public async Task<IActionResult> GetPromotions() => Ok(await _retentionService.GetSegmentPromotionsAsync());

        [HttpPost("manager/retention/promotions")]
        public async Task<IActionResult> CreatePromotion([FromBody] SegmentPromotionRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try { return Ok(await _retentionService.CreateSegmentPromotionAsync(request)); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }

        [HttpPut("manager/retention/promotions/{id:int}")]
        public async Task<IActionResult> UpdatePromotion(int id, [FromBody] SegmentPromotionRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try { return Ok(await _retentionService.UpdateSegmentPromotionAsync(id, request)); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }

        [HttpPost("manager/retention/promotions/{id:int}/archive")]
        public async Task<IActionResult> ArchivePromotion(int id, [FromBody] ArchivePromotionRequest? request)
        {
            try { return await _retentionService.ArchiveSegmentPromotionAsync(id, request?.Reason) ? Ok(new { message = "Promotion archived." }) : NotFound(); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }

        [HttpGet("manager/retention/inactive-customers")]
        public async Task<IActionResult> GetInactiveCustomers() => Ok(await _retentionService.GetInactiveCustomersAsync());

        [HttpPost("manager/retention/reengagement")]
        public async Task<IActionResult> CreateReengagement([FromBody] SegmentPromotionRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try { return Ok(await _retentionService.CreateReengagementCampaignAsync(request)); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }
    }
}