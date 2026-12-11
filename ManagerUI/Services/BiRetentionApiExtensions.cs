using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace ManagerUI.Services
{
    public partial class ApiService
    {
        private static readonly JsonSerializerOptions _biJsonOpts = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public async Task<ComprehensiveBiDashboardDto> GetComprehensiveBiDashboardAsync(DateTime? from = null, DateTime? to = null, int? inactiveDays = null)
        {
            var query = new List<string>();
            if (from.HasValue) query.Add($"fromDate={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-dd"))}");
            if (to.HasValue) query.Add($"toDate={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-dd"))}");
            if (inactiveDays is > 0) query.Add($"inactiveDays={inactiveDays.Value}");
            string url = "manager/bi/dashboard" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            var res = await _http.GetAsync(url);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<ComprehensiveBiDashboardDto>(_biJsonOpts)) ?? new ComprehensiveBiDashboardDto();
        }

        public async Task UpdateBiActionStatusAsync(string actionKey, string status)
        {
            var res = await _http.PutAsJsonAsync($"manager/bi/actions/{Uri.EscapeDataString(actionKey)}/status", new { Status = status });
            if (!res.IsSuccessStatusCode) throw new Exception(await res.Content.ReadAsStringAsync());
        }

        public async Task<List<LoyaltyRewardDto>> GetLoyaltyRewardsAsync()
        {
            var res = await _http.GetAsync("manager/retention/rewards");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<LoyaltyRewardDto>>(_biJsonOpts)) ?? new();
        }

        public async Task SaveLoyaltyRewardAsync(LoyaltyRewardDto reward, int? id = null)
        {
            HttpResponseMessage res = id is > 0
                ? await _http.PutAsJsonAsync($"manager/retention/rewards/{id.Value}", reward)
                : await _http.PostAsJsonAsync("manager/retention/rewards", reward);
            if (!res.IsSuccessStatusCode) throw new Exception(await res.Content.ReadAsStringAsync());
        }

        public async Task RedeemLoyaltyRewardAsync(int customerId, int rewardId)
        {
            var res = await _http.PostAsJsonAsync("manager/retention/rewards/redeem", new { CustomerId = customerId, LoyaltyRewardId = rewardId });
            if (!res.IsSuccessStatusCode) throw new Exception(await res.Content.ReadAsStringAsync());
        }

        public async Task<List<RewardRedemptionDto>> GetRewardRedemptionsAsync()
        {
            var res = await _http.GetAsync("manager/retention/redemptions");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<RewardRedemptionDto>>(_biJsonOpts)) ?? new();
        }

        public async Task<List<SegmentPromotionDto>> GetSegmentPromotionsAsync()
        {
            var res = await _http.GetAsync("manager/retention/promotions");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<SegmentPromotionDto>>(_biJsonOpts)) ?? new();
        }

        public async Task CreateSegmentPromotionAsync(SegmentPromotionRequestDto req)
        {
            var res = await _http.PostAsJsonAsync("manager/retention/promotions", req);
            if (!res.IsSuccessStatusCode) throw new Exception(await res.Content.ReadAsStringAsync());
        }

        public async Task<List<BiCustomerDetailDto>> GetInactiveCustomersAsync()
        {
            var res = await _http.GetAsync("manager/retention/inactive-customers");
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<List<BiCustomerDetailDto>>(_biJsonOpts)) ?? new();
        }

        public async Task CreateReengagementCampaignAsync(SegmentPromotionRequestDto req)
        {
            var res = await _http.PostAsJsonAsync("manager/retention/reengagement", req);
            if (!res.IsSuccessStatusCode) throw new Exception(await res.Content.ReadAsStringAsync());
        }

        public async Task<GeneratedReportDto> GetStructuredReportAsync(string reportType, DateTime? from = null, DateTime? to = null)
        {
            var query = new List<string> { $"type={Uri.EscapeDataString(reportType)}" };
            if (from.HasValue) query.Add($"fromDate={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-dd"))}");
            if (to.HasValue) query.Add($"toDate={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-dd"))}");
            var res = await _http.GetAsync("manager/reports/data?" + string.Join("&", query));
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<GeneratedReportDto>(_biJsonOpts)) ?? new GeneratedReportDto();
        }
    }

    public class ChartPointDto
    {
        public string Label { get; set; } = string.Empty;
        public decimal Value { get; set; }
        public int SecondaryCount { get; set; }
        public string DetailSummary { get; set; } = string.Empty;
    }

    public class BiCustomerDetailDto
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public string Segment { get; set; } = string.Empty;
        public int PurchaseCount { get; set; }
        public decimal TotalSpent { get; set; }
        public int LoyaltyPoints { get; set; }
        public DateTime RegisteredAt { get; set; }
        public DateTime? LastPurchaseDate { get; set; }
        public int? DaysSinceLastPurchase { get; set; }
        public string PreviousActivitySummary { get; set; } = string.Empty;
    }

    public class BiProductDrilldownDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int TotalQuantity { get; set; }
        public decimal TotalRevenue { get; set; }
        public List<BiProductPurchaseRowDto> Purchases { get; set; } = new();
    }

    public class BiProductPurchaseRowDto
    {
        public int PurchaseId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal SubTotal { get; set; }
        public DateTime PurchaseDate { get; set; }
    }

    public class BiSupportRecordDto
    {
        public int CustomerSupportId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class BiRetentionTrendPointDto
    {
        public string MonthLabel { get; set; } = string.Empty;
        public int RetainedCustomers { get; set; }
        public int ChurnedCustomers { get; set; }
        public decimal RetentionRatePercent { get; set; }
    }

    public class BiRecommendedActionDto
    {
        public string ActionKey { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string BiFinding { get; set; } = string.Empty;
        public string RecommendedAction { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public string DrilldownType { get; set; } = string.Empty;
    }

    public class ComprehensiveBiDashboardDto
    {
        public string TenantCode { get; set; } = string.Empty;
        public int InactivityThresholdDays { get; set; } = 30;
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int TotalCustomers { get; set; }
        public int NewCustomers { get; set; }
        public int RepeatCustomers { get; set; }
        public decimal CustomerRetentionRate { get; set; }
        public int InactiveCustomers { get; set; }
        public decimal AveragePurchaseFrequency { get; set; }

        public List<BiCustomerDetailDto> AllCustomerDetails { get; set; } = new();
        public List<BiCustomerDetailDto> NewCustomerDetails { get; set; } = new();
        public List<BiCustomerDetailDto> RepeatCustomerDetails { get; set; } = new();
        public List<BiCustomerDetailDto> RetainedCustomerDetails { get; set; } = new();
        public List<BiCustomerDetailDto> InactiveCustomerDetails { get; set; } = new();
        public List<BiCustomerDetailDto> NeverPurchasedDetails { get; set; } = new();

        public List<ChartPointDto> CustomerGrowthOverTime { get; set; } = new();
        public List<ChartPointDto> CustomerSegmentation { get; set; } = new();
        public List<ChartPointDto> PurchaseFrequencyDistribution { get; set; } = new();
        public List<ChartPointDto> MostPreferredProducts { get; set; } = new();
        public List<BiRetentionTrendPointDto> RetentionVsLossTrend { get; set; } = new();
        public List<ChartPointDto> SupportAnalysis { get; set; } = new();

        public List<BiProductDrilldownDto> ProductDrilldowns { get; set; } = new();
        public List<BiSupportRecordDto> SupportRecords { get; set; } = new();
        public List<BiRecommendedActionDto> RecommendedActions { get; set; } = new();
    }

    public class LoyaltyRewardDto
    {
        public int LoyaltyRewardId { get; set; }
        public string RewardName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int PointsRequired { get; set; }
        public string RewardValueDisplay { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class RewardRedemptionDto
    {
        public int RewardRedemptionId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int LoyaltyRewardId { get; set; }
        public string RewardName { get; set; } = string.Empty;
        public int PointsUsed { get; set; }
        public DateTime RedeemedAt { get; set; }
        public string RedeemedBy { get; set; } = string.Empty;
    }

    public class SegmentPromotionRequestDto
    {
        public string PromoName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DiscountDisplay { get; set; } = string.Empty;
        public decimal DiscountPercent { get; set; }
        public string TargetSegment { get; set; } = "All";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; } = true;
        public List<int>? SpecificCustomerIds { get; set; }
    }

    public class SegmentPromotionDto
    {
        public int PromotionId { get; set; }
        public string PromoName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DiscountDisplay { get; set; } = string.Empty;
        public decimal DiscountPercent { get; set; }
        public string TargetSegment { get; set; } = "All";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public string ComputedStatus { get; set; } = "Active";
        public int TargetedCustomerCount { get; set; }
        public int ConvertedPurchaseCount { get; set; }
        public decimal ConversionRatePercent { get; set; }
        public List<PromotionParticipantDto> Participants { get; set; } = new();
    }

    public class PromotionParticipantDto
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public DateTime AssignedAt { get; set; }
        public bool HasPurchasedAfter { get; set; }
        public DateTime? ResultingPurchaseDate { get; set; }
    }

    public class GeneratedReportDto
    {
        public string ReportType { get; set; } = string.Empty;
        public string TenantCode { get; set; } = string.Empty;
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public string SummaryText { get; set; } = string.Empty;
        public List<string> Columns { get; set; } = new();
        public List<Dictionary<string, string>> Rows { get; set; } = new();
    }
}