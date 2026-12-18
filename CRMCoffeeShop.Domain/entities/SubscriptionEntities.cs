using System;
using System.Collections.Generic;
using System.Linq;

namespace CRMCoffeeShop.domain.entities
{
    public static class SubscriptionFeatureKeys
    {
        public const string BiAnalytics = "BI_ANALYTICS";
        public const string AdvancedReports = "ADVANCED_REPORTS";
        public const string BranchManagement = "BRANCH_MANAGEMENT";
        public const string FunctionRooms = "FUNCTION_ROOMS";
        public const string CloudSync = "CLOUD_SYNC";
        public const string Actions = "ACTIONS";

        public static readonly (string Key, string DisplayName, string Description)[] Catalog =
        {
            (BiAnalytics, "Business Intelligence Dashboard", "Executive BI KPIs, trend charts, segmentation, and recommended actions."),
            (AdvancedReports, "Advanced Reports & Exports", "Structured CRM/BI reports with CSV and PDF export."),
            (BranchManagement, "Branch Management", "Manage tenant branch profile and organizational details."),
            (FunctionRooms, "Function Room Management", "Configure and manage coffee shop function rooms and capacities."),
            (CloudSync, "Manual Cloud Backup Sync", "Trigger on-demand cloud synchronization from the tenant portal."),
            (Actions, "Actions", "Customer retention, promotions, and email campaigns.")
        };

        public static bool IsKnownFeature(string? key) =>
            !string.IsNullOrWhiteSpace(key) &&
            Catalog.Any(c => c.Key.Equals(key.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public class SubscriptionPlan
    {
        public int SubscriptionPlanId { get; set; }
        public string PlanCode { get; set; } = string.Empty; // BASIC, STANDARD, ENTERPRISE
        public string PlanName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal MonthlyPrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<SubscriptionPlanFeature> Features { get; set; } = new List<SubscriptionPlanFeature>();
        public ICollection<TenantSubscription> TenantSubscriptions { get; set; } = new List<TenantSubscription>();
    }

    public class SubscriptionPlanFeature
    {
        public int SubscriptionPlanFeatureId { get; set; }
        public int SubscriptionPlanId { get; set; }
        public string FeatureKey { get; set; } = string.Empty;
        public bool IsEnabled { get; set; } = true;

        public SubscriptionPlan? SubscriptionPlan { get; set; }
    }

    public class TenantSubscription
    {
        public int TenantSubscriptionId { get; set; }
        public string TenantCode { get; set; } = string.Empty; // Matches Company.CompanyCode
        public int SubscriptionPlanId { get; set; }
        public string Status { get; set; } = "Active"; // Active, Suspended, Expired, Cancelled
        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime EndDate { get; set; } = DateTime.UtcNow.AddYears(1);
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public string UpdatedBy { get; set; } = "System";

        public SubscriptionPlan? SubscriptionPlan { get; set; }
    }
}