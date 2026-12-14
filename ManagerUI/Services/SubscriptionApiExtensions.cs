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
        private static readonly JsonSerializerOptions SubJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public TenantSubscriptionClientDto? CurrentSubscription { get; private set; }

        public bool HasFeature(string featureKey) =>
            Role.Equals("Super Admin", StringComparison.OrdinalIgnoreCase) ||
            (CurrentSubscription?.HasFeature(featureKey) ?? false);

        // --- SUBSCRIPTION METHODS ---
        public async Task<TenantSubscriptionClientDto?> GetMySubscriptionAsync(bool forceRefresh = false)
        {
            if (!forceRefresh && CurrentSubscription != null) return CurrentSubscription;

            using var resp = await _http.GetAsync("auth/subscription");
            if (!resp.IsSuccessStatusCode)
            {
                CurrentSubscription = new TenantSubscriptionClientDto
                {
                    TenantCode = TenantCode,
                    PlanCode = "INACTIVE",
                    PlanName = "Inactive",
                    IsValid = false
                };
                return CurrentSubscription;
            }

            CurrentSubscription = await resp.Content.ReadFromJsonAsync<TenantSubscriptionClientDto>(SubJsonOptions);
            return CurrentSubscription;
        }

        public async Task<List<FeatureCatalogItemClientDto>> GetFeatureCatalogAsync()
        {
            using var resp = await _http.GetAsync("system/subscriptions/features");
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<List<FeatureCatalogItemClientDto>>(SubJsonOptions) ?? new();
        }

        public async Task<List<SubscriptionPlanClientDto>> GetSubscriptionPlansAsync()
        {
            using var resp = await _http.GetAsync("system/subscriptions/plans");
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<List<SubscriptionPlanClientDto>>(SubJsonOptions) ?? new();
        }

        public async Task<SubscriptionPlanClientDto> SaveSubscriptionPlanAsync(SubscriptionPlanSaveClientRequest req, int? id = null)
        {
            using var resp = id is > 0
                ? await _http.PutAsJsonAsync($"system/subscriptions/plans/{id.Value}", req)
                : await _http.PostAsJsonAsync("system/subscriptions/plans", req);

            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<SubscriptionPlanClientDto>(SubJsonOptions))!;
        }

        public async Task<List<TenantSubscriptionClientDto>> GetAllTenantSubscriptionsAsync()
        {
            using var resp = await _http.GetAsync("system/subscriptions/tenants");
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<List<TenantSubscriptionClientDto>>(SubJsonOptions) ?? new();
        }

        public async Task<TenantSubscriptionClientDto> AssignTenantSubscriptionAsync(AssignTenantSubscriptionClientRequest req)
        {
            using var resp = await _http.PostAsJsonAsync("system/subscriptions/tenants", req);
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<TenantSubscriptionClientDto>(SubJsonOptions))!;
        }
    }

    // --- SUBSCRIPTION DTOs ONLY ---
    public class FeatureCatalogItemClientDto { public string FeatureKey { get; set; } = string.Empty; public string DisplayName { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; }
    public class SubscriptionPlanClientDto { public int SubscriptionPlanId { get; set; } public string PlanCode { get; set; } = string.Empty; public string PlanName { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public decimal MonthlyPrice { get; set; } public bool IsActive { get; set; } public List<string> EnabledFeatures { get; set; } = new(); }
    public class SubscriptionPlanSaveClientRequest { public string PlanCode { get; set; } = string.Empty; public string PlanName { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public decimal MonthlyPrice { get; set; } public bool IsActive { get; set; } = true; public List<string> EnabledFeatures { get; set; } = new(); }
    public class TenantSubscriptionClientDto { public int TenantSubscriptionId { get; set; } public string TenantCode { get; set; } = string.Empty; public string TenantName { get; set; } = string.Empty; public int SubscriptionPlanId { get; set; } public string PlanCode { get; set; } = string.Empty; public string PlanName { get; set; } = string.Empty; public string Status { get; set; } = "Active"; public string EffectiveStatus { get; set; } = "Active"; public bool IsValid { get; set; } public DateTime StartDate { get; set; } public DateTime EndDate { get; set; } public List<string> EnabledFeatures { get; set; } = new(); public bool HasFeature(string featureKey) => IsValid && EnabledFeatures.Contains(featureKey, StringComparer.OrdinalIgnoreCase); }
    public class AssignTenantSubscriptionClientRequest { public string TenantCode { get; set; } = string.Empty; public int SubscriptionPlanId { get; set; } public string Status { get; set; } = "Active"; public DateTime StartDate { get; set; } = DateTime.Today; public DateTime EndDate { get; set; } = DateTime.Today.AddYears(1); }
}