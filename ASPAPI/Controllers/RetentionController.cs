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

        [HttpGet("manager/retention/rewards")]
        public async Task<IActionResult> GetRewards() => Ok(await _retentionService.GetRewardsAsync());

        [HttpPost("manager/retention/rewards")]
        public async Task<IActionResult> CreateReward([FromBody] LoyaltyRewardRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try { return Ok(await _retentionService.SaveRewardAsync(request)); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }

        [HttpPut("manager/retention/rewards/{id:int}")]
        public async Task<IActionResult> UpdateReward(int id, [FromBody] LoyaltyRewardRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            try { return Ok(await _retentionService.SaveRewardAsync(request, id)); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }

        [HttpPost("manager/retention/rewards/redeem")]
        public async Task<IActionResult> RedeemReward([FromBody] RedeemRewardRequest request)
        {
            try { return Ok(await _retentionService.RedeemRewardAsync(request)); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }

        [HttpGet("manager/retention/redemptions")]
        public async Task<IActionResult> GetRedemptions() => Ok(await _retentionService.GetRedemptionHistoryAsync());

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