using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.domain.entities;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers
{
    [ApiController]
    [RequireFeature(SubscriptionFeatureKeys.AdvancedReports)]
    public class ReportsController : ControllerBase
    {
        private readonly IReportsService _reportsService;

        public ReportsController(IReportsService reportsService)
        {
            _reportsService = reportsService;
        }

        [HttpGet("manager/reports/filter-options")]
        public async Task<IActionResult> GetFilterOptions()
        {
            return Ok(await _reportsService.GetFilterOptionsAsync());
        }

        [HttpGet("manager/reports/data")]
        public async Task<IActionResult> GetStructuredReport(
            [FromQuery] string type = "Customer Loyalty & Retention Report",
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] string? customer = null,
            [FromQuery] string? reward = null,
            [FromQuery] string? activityType = null,
            [FromQuery] string? status = null,
            [FromQuery] string? issuedBy = null)
        {
            return Ok(await _reportsService.GenerateReportAsync(
                type, fromDate, toDate, customer, reward, activityType, status, issuedBy));
        }

        [HttpGet("manager/reports/details")]
        public async Task<IActionResult> GetReportDetails(
            [FromQuery] string type,
            [FromQuery] string recordKey,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            return Ok(await _reportsService.GetReportRecordDetailsAsync(type, recordKey, fromDate, toDate));
        }
    }
}