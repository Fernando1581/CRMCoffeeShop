using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMCoffeeShop.api.Dtos;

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
    public string Status { get; set; } = "Pending"; // Pending, In Progress, Completed
    public string DrilldownType { get; set; } = string.Empty; // InactiveCustomers, RepeatCustomers, Complaints, TopProducts
}

public class UpdateBiActionStatusRequest
{
    [Required] public string Status { get; set; } = "Pending";
}

public class ComprehensiveBiDashboardDto
{
    public string TenantCode { get; set; } = string.Empty;
    public int InactivityThresholdDays { get; set; } = 30;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }

    // 6 Core KPIs
    public int TotalCustomers { get; set; }
    public int NewCustomers { get; set; }
    public int RepeatCustomers { get; set; }
    public decimal CustomerRetentionRate { get; set; }
    public int InactiveCustomers { get; set; }
    public decimal AveragePurchaseFrequency { get; set; }

    // KPI Drilldown Lists
    public List<BiCustomerDetailDto> AllCustomerDetails { get; set; } = new();
    public List<BiCustomerDetailDto> NewCustomerDetails { get; set; } = new();
    public List<BiCustomerDetailDto> RepeatCustomerDetails { get; set; } = new();
    public List<BiCustomerDetailDto> RetainedCustomerDetails { get; set; } = new();
    public List<BiCustomerDetailDto> InactiveCustomerDetails { get; set; } = new();
    public List<BiCustomerDetailDto> NeverPurchasedDetails { get; set; } = new();

    // 6 Graphs
    public List<ChartPointDto> CustomerGrowthOverTime { get; set; } = new();
    public List<ChartPointDto> CustomerSegmentation { get; set; } = new();
    public List<ChartPointDto> PurchaseFrequencyDistribution { get; set; } = new();
    public List<ChartPointDto> MostPreferredProducts { get; set; } = new();
    public List<BiRetentionTrendPointDto> RetentionVsLossTrend { get; set; } = new();
    public List<ChartPointDto> SupportAnalysis { get; set; } = new();

    // Graph Drilldown Collections
    public List<BiProductDrilldownDto> ProductDrilldowns { get; set; } = new();
    public List<BiSupportRecordDto> SupportRecords { get; set; } = new();

    // Recommended Actions
    public List<BiRecommendedActionDto> RecommendedActions { get; set; } = new();
}

// ---------- Retention Management DTOs ----------
public class LoyaltyRewardRequest
{
    [Required, MaxLength(200)] public string RewardName { get; set; } = string.Empty;
    [MaxLength(500)] public string Description { get; set; } = string.Empty;
    [Range(1, 100_000)] public int PointsRequired { get; set; }
    [Required, MaxLength(100)] public string RewardValueDisplay { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class RedeemRewardRequest
{
    public int CustomerId { get; set; }
    public int LoyaltyRewardId { get; set; }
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

public class SegmentPromotionRequest
{
    [Required, MaxLength(200)] public string PromoName { get; set; } = string.Empty;
    [MaxLength(500)] public string Description { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string DiscountDisplay { get; set; } = string.Empty;
    [Range(0, 100)] public decimal DiscountPercent { get; set; }
    [Required] public string TargetSegment { get; set; } = "All"; // All, New, Regular, High-Value, Inactive
    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime EndDate { get; set; } = DateTime.UtcNow.Date.AddDays(30);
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
    public string ComputedStatus { get; set; } = "Active"; // Active, Scheduled, Expired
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