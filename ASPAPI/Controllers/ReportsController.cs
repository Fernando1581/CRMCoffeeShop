using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Services;
using Microsoft.AspNetCore.Mvc;

namespace CRMCoffeeShop.api.Controllers
{
    [ApiController]
    public class ReportsController : ControllerBase
    {
        private readonly IReportsService _reportsService;

        public ReportsController(IReportsService reportsService)
        {
            _reportsService = reportsService;
        }

        [HttpGet("manager/reports/data")]
        public async Task<IActionResult> GetStructuredReport(
            [FromQuery] string type = "Customer Activity Report",
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null)
        {
            return Ok(await _reportsService.GenerateReportAsync(type, fromDate, toDate));
        }
    }
} 