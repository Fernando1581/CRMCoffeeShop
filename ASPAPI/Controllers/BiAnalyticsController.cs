using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers
{
    [ApiController]
    [RequireFeature(SubscriptionFeatureKeys.BiAnalytics)]
    public class BiAnalyticsController : ControllerBase
    {
        private readonly IBiAnalyticsService _biService;

        public BiAnalyticsController(IBiAnalyticsService biService)
        {
            _biService = biService;
        }

        [HttpGet("manager/bi/dashboard")]
        public async Task<IActionResult> GetDashboard(
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? inactiveDays = null)
        {
            return Ok(await _biService.GetComprehensiveDashboardAsync(fromDate, toDate, inactiveDays));
        }

        [HttpGet("manager/bi/analysis")]
        public async Task<IActionResult> AnalyzeKpi(
            [FromQuery] string metric,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            try { return Ok(await _biService.AnalyzeKpiAsync(metric, fromDate, toDate)); }
            catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
        }

        [HttpPut("manager/bi/actions/{actionKey}/status")]
        public async Task<IActionResult> UpdateActionStatus(string actionKey, [FromBody] UpdateBiActionStatusRequest request)
        {
            try
            {
                await _biService.UpdateActionStatusAsync(actionKey, request.Status);
                return Ok(new { message = "Action status updated." });
            }
            catch (UnauthorizedAccessException ex) { return StatusCode(403, new { message = ex.Message }); }
            catch (Exception ex) { return BadRequest(new { message = ex.Message }); }
        }
    }
}