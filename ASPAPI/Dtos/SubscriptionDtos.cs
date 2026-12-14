using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMCoffeeShop.api.Dtos;

public class FeatureCatalogItemDto
{
    public string FeatureKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class SubscriptionPlanDto
{
    public int SubscriptionPlanId { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal MonthlyPrice { get; set; }
    public bool IsActive { get; set; }
    public List<string> EnabledFeatures { get; set; } = new();
}

public class SubscriptionPlanSaveRequest
{
    [Required, MaxLength(50)]
    public string PlanCode { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    public string PlanName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Range(0, 1_000_000)]
    public decimal MonthlyPrice { get; set; }

    public bool IsActive { get; set; } = true;

    public List<string> EnabledFeatures { get; set; } = new();
}

public class TenantSubscriptionDto
{
    public int TenantSubscriptionId { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public string TenantName { get; set; } = string.Empty;
    public int SubscriptionPlanId { get; set; }
    public string PlanCode { get; set; } = string.Empty;
    public string PlanName { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public string EffectiveStatus { get; set; } = "Active";
    public bool IsValid { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public List<string> EnabledFeatures { get; set; } = new();
}

public class AssignTenantSubscriptionRequest
{
    [Required, MaxLength(50)]
    public string TenantCode { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int SubscriptionPlanId { get; set; }

    [Required]
    public string Status { get; set; } = "Active"; // Active, Suspended, Expired, Cancelled

    public DateTime StartDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime EndDate { get; set; } = DateTime.UtcNow.Date.AddYears(1);
}