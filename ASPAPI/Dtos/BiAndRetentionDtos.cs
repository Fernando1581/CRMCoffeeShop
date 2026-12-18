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
    public string SupportingEvidence { get; set; } = string.Empty;
    public string ExpectedOutcome { get; set; } = string.Empty;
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
    [Required, MaxLength(1000)] public string ReasonForCreation { get; set; } = string.Empty;
    [MaxLength(2000)] public string SupportingEvidence { get; set; } = string.Empty;
    [Required, MaxLength(1000)] public string StrategicObjective { get; set; } = string.Empty;
    [Required, MaxLength(100)] public string DiscountDisplay { get; set; } = string.Empty;
    [Range(0, 100)] public decimal DiscountPercent { get; set; }
    [Required] public string TargetSegment { get; set; } = "All"; // All, New, Regular, High-Value, Inactive
    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime EndDate { get; set; } = DateTime.UtcNow.Date.AddDays(30);
    public bool IsActive { get; set; } = true;
    public List<int>? SpecificCustomerIds { get; set; }
    [MaxLength(100)] public string SourceKpi { get; set; } = string.Empty;
    public DateTime? BiAnalysisDate { get; set; }
    public DateTime? BiFromDate { get; set; }
    public DateTime? BiToDate { get; set; }
}

public class SegmentPromotionDto
{
    public int PromotionId { get; set; }
    public string PromoName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ReasonForCreation { get; set; } = string.Empty;
    public string SupportingEvidence { get; set; } = string.Empty;
    public string StrategicObjective { get; set; } = string.Empty;
    public string SourceKpi { get; set; } = string.Empty;
    public DateTime? BiAnalysisDate { get; set; }
    public DateTime? BiFromDate { get; set; }
    public DateTime? BiToDate { get; set; }
    public string DiscountDisplay { get; set; } = string.Empty;
    public decimal DiscountPercent { get; set; }
    public string TargetSegment { get; set; } = "All";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public string ComputedStatus { get; set; } = "Active"; // Active, Scheduled, Inactive, Expired
    public int TargetedCustomerCount { get; set; }
    public int ConvertedPurchaseCount { get; set; }
    public decimal ConversionRatePercent { get; set; }
    public string AttributionNote { get; set; } = "Post-assignment purchase timing is not proof of campaign causation.";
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

public class RetentionCustomerDto
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int LoyaltyPoints { get; set; }
    public int VisitCount { get; set; }
    public decimal TotalSpent { get; set; }
    public int MonthlyCoffeeCount { get; set; }
    public string QualifyingMonthLabel { get; set; } = string.Empty;
    public DateTime? LastPurchaseDate { get; set; }
    public int DaysSinceLastPurchase { get; set; }
    public bool IsLoyalVip { get; set; }
    public bool IsInactive { get; set; }
    public bool IsAtRisk { get; set; }
    public bool IsReactivated { get; set; }
    public bool IsFrequent { get; set; }
    public string SegmentTag { get; set; } = "Regular";
    public int RewardsReceivedCount { get; set; }
}

public class RetentionCatalogItemDto
{
    public string SourceType { get; set; } = "Promotion"; // Promotion | LoyaltyReward
    public int ItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string ReasonForCreation { get; set; } = string.Empty;
    public string SupportingEvidence { get; set; } = string.Empty;
    public string StrategicObjective { get; set; } = string.Empty;
    public string OfferDisplay { get; set; } = string.Empty;
    public string TargetSegment { get; set; } = "All";
    public int PointsRequired { get; set; }
    public decimal DiscountPercent { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; }
    public string ComputedStatus { get; set; } = "Active"; // Active, Inactive, Scheduled, Expired
    public bool IsUsable { get; set; }
    public int IssuedCount { get; set; }
    public int ConvertedCount { get; set; }
    public decimal ConversionRatePercent { get; set; }
}

public class IssueRewardRequest
{
    [MinLength(1, ErrorMessage = "At least one customer must be selected.")]
    public List<int> CustomerIds { get; set; } = new();

    [Required]
    public string SourceType { get; set; } = "Promotion"; // Promotion | LoyaltyReward

    [Range(1, int.MaxValue, ErrorMessage = "Please select an active reward or promotion.")]
    public int ItemId { get; set; }

    [Required(ErrorMessage = "Reason is required before sending a reward.")]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}

public class RewardAuditRecordDto
{
    public int AuditLogId { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int RewardId { get; set; }
    public string RewardType { get; set; } = string.Empty; // Promotion | Loyalty Reward
    public string RewardName { get; set; } = string.Empty;
    public string RewardDisplay { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime IssuedAt { get; set; }
    public string IssuedBy { get; set; } = string.Empty;
    public string ActorRole { get; set; } = string.Empty;
    public string Status { get; set; } = "Issued";
}

public class IssueRewardResultDto
{
    public int IssuedCount { get; set; }
    public string RewardName { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public List<RewardAuditRecordDto> Records { get; set; } = new();
}

// ---------- Reports DTOs ----------
public class ReportKpiDto
{
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public class ReportFilterOptionsDto
{
    public List<string> Customers { get; set; } = new();
    public List<string> RewardsAndPromotions { get; set; } = new();
    public List<string> IssuedByUsers { get; set; } = new();
    public List<string> ActivityTypes { get; set; } = new();
    public List<string> Statuses { get; set; } = new();
}

public class ReportDetailDto
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public Dictionary<string, string> SummaryFields { get; set; } = new();
    public string DetailTableTitle { get; set; } = string.Empty;
    public List<string> Columns { get; set; } = new();
    public List<Dictionary<string, string>> Rows { get; set; } = new();
}

public class GeneratedReportDto
{
    public string ReportType { get; set; } = string.Empty;
    public string TenantCode { get; set; } = string.Empty;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public string SummaryText { get; set; } = string.Empty;
    public string HeadlineSummary { get; set; } = string.Empty;
    public List<ReportKpiDto> Kpis { get; set; } = new();
    public List<string> Columns { get; set; } = new();
    public List<Dictionary<string, string>> Rows { get; set; } = new();
    public List<string> RowKeys { get; set; } = new();
}

public class BiKpiAnalysisDto
{
    public string MetricKey { get; set; } = string.Empty;
    public string MetricName { get; set; } = string.Empty;
    public decimal CurrentValue { get; set; }
    public decimal PreviousValue { get; set; }
    public decimal ChangeValue { get; set; }
    public decimal? ChangePercent { get; set; }
    public string Unit { get; set; } = "number";
    public string Direction { get; set; } = "neutral";
    public string Interpretation { get; set; } = string.Empty;
    public string BusinessObservation { get; set; } = string.Empty;
    public string RecommendedAction { get; set; } = string.Empty;
    public string RelatedModule { get; set; } = string.Empty;
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public DateTime PreviousFromDate { get; set; }
    public DateTime PreviousToDate { get; set; }
}
