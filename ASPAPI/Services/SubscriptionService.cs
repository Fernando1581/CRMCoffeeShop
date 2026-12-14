using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using CRMCoffeeShop.infrastructure.security; // FIXED
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

public interface ISubscriptionService
{
    List<FeatureCatalogItemDto> GetFeatureCatalog();
    Task<List<SubscriptionPlanDto>> GetPlansAsync();
    Task<SubscriptionPlanDto> SavePlanAsync(SubscriptionPlanSaveRequest req, int? planId = null);
    Task<List<TenantSubscriptionDto>> GetAllTenantSubscriptionsAsync();
    Task<TenantSubscriptionDto> GetTenantSubscriptionAsync(string tenantCode);
    Task<TenantSubscriptionDto> AssignTenantSubscriptionAsync(AssignTenantSubscriptionRequest req);
    Task<(bool IsAllowed, string? DenialReason, TenantSubscriptionDto? Subscription)> ValidateTenantAccessAsync(
        string tenantCode,
        string? requiredFeatureKey = null);
}

public class SubscriptionService(
    MasterCrmDBContext masterDb,
    ITenantContextProvider tenantProvider) : ISubscriptionService
{
    public List<FeatureCatalogItemDto> GetFeatureCatalog() =>
        SubscriptionFeatureKeys.Catalog
            .Select(f => new FeatureCatalogItemDto
            {
                FeatureKey = f.Key,
                DisplayName = f.DisplayName,
                Description = f.Description
            })
            .ToList();

    public async Task<List<SubscriptionPlanDto>> GetPlansAsync()
    {
        var plans = await masterDb.SubscriptionPlans
            .AsNoTracking()
            .Include(p => p.Features)
            .OrderBy(p => p.MonthlyPrice)
            .ToListAsync();

        return plans.Select(MapPlanDto).ToList();
    }

    public async Task<SubscriptionPlanDto> SavePlanAsync(SubscriptionPlanSaveRequest req, int? planId = null)
    {
        RoleGuard.EnsureSuperAdmin(tenantProvider);

        var code = req.PlanCode.Trim().ToUpperInvariant();
        var name = req.PlanName.Trim();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Plan code and plan name are required.");

        var validFeatureKeys = (req.EnabledFeatures ?? new List<string>())
            .Where(SubscriptionFeatureKeys.IsKnownFeature)
            .Select(k => k.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        SubscriptionPlan plan;
        if (planId is > 0)
        {
            plan = await masterDb.SubscriptionPlans
                       .Include(p => p.Features)
                       .FirstOrDefaultAsync(p => p.SubscriptionPlanId == planId.Value)
                   ?? throw new InvalidOperationException("Subscription plan not found.");

            if (await masterDb.SubscriptionPlans.AnyAsync(p => p.PlanCode == code && p.SubscriptionPlanId != plan.SubscriptionPlanId))
                throw new InvalidOperationException($"Plan code '{code}' is already in use.");

            plan.PlanCode = code;
            plan.PlanName = name;
            plan.Description = req.Description?.Trim() ?? string.Empty;
            plan.MonthlyPrice = req.MonthlyPrice;
            plan.IsActive = req.IsActive;

            masterDb.SubscriptionPlanFeatures.RemoveRange(plan.Features);
            await masterDb.SaveChangesAsync();

            foreach (var key in validFeatureKeys)
            {
                masterDb.SubscriptionPlanFeatures.Add(new SubscriptionPlanFeature
                {
                    SubscriptionPlanId = plan.SubscriptionPlanId,
                    FeatureKey = key,
                    IsEnabled = true
                });
            }
        }
        else
        {
            if (await masterDb.SubscriptionPlans.AnyAsync(p => p.PlanCode == code))
                throw new InvalidOperationException($"Plan code '{code}' already exists.");

            plan = new SubscriptionPlan
            {
                PlanCode = code,
                PlanName = name,
                Description = req.Description?.Trim() ?? string.Empty,
                MonthlyPrice = req.MonthlyPrice,
                IsActive = req.IsActive,
                CreatedAt = DateTime.UtcNow
            };
            masterDb.SubscriptionPlans.Add(plan);
            await masterDb.SaveChangesAsync();

            foreach (var key in validFeatureKeys)
            {
                masterDb.SubscriptionPlanFeatures.Add(new SubscriptionPlanFeature
                {
                    SubscriptionPlanId = plan.SubscriptionPlanId,
                    FeatureKey = key,
                    IsEnabled = true
                });
            }
        }

        await masterDb.SaveChangesAsync();

        await TryWriteMasterAuditAsync(
            tenantCode: "ALL",
            entityType: "SubscriptionPlan",
            entityId: plan.SubscriptionPlanId,
            entityName: $"{plan.PlanCode} - {plan.PlanName}",
            action: planId is > 0 ? "Updated" : "Created",
            reason: $"Saved subscription plan '{plan.PlanName}'");

        var reloaded = await masterDb.SubscriptionPlans
            .AsNoTracking()
            .Include(p => p.Features)
            .FirstAsync(p => p.SubscriptionPlanId == plan.SubscriptionPlanId);

        return MapPlanDto(reloaded);
    }

    public async Task<List<TenantSubscriptionDto>> GetAllTenantSubscriptionsAsync()
    {
        var companies = await masterDb.Companies.AsNoTracking().OrderBy(c => c.CompanyCode).ToListAsync();
        var subs = await masterDb.TenantSubscriptions
            .AsNoTracking()
            .Include(s => s.SubscriptionPlan)
            .ThenInclude(p => p!.Features)
            .ToListAsync();

        var subMap = subs.ToDictionary(s => s.TenantCode, StringComparer.OrdinalIgnoreCase);

        return companies.Select(c =>
        {
            if (subMap.TryGetValue(c.CompanyCode, out var s))
                return MapTenantSubDto(c, s);

            return new TenantSubscriptionDto
            {
                TenantCode = c.CompanyCode,
                TenantName = c.CompanyName,
                Status = "Unassigned",
                EffectiveStatus = "Unassigned",
                IsValid = false
            };
        }).ToList();
    }

    public async Task<TenantSubscriptionDto> GetTenantSubscriptionAsync(string tenantCode)
    {
        var normalized = TenantContextProvider.NormalizeTenant(tenantCode);
        var company = await masterDb.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CompanyCode.ToLower() == normalized.ToLower());

        var sub = await masterDb.TenantSubscriptions
            .AsNoTracking()
            .Include(s => s.SubscriptionPlan)
            .ThenInclude(p => p!.Features)
            .FirstOrDefaultAsync(s => s.TenantCode.ToLower() == normalized.ToLower());

        if (sub is null)
        {
            return new TenantSubscriptionDto
            {
                TenantCode = normalized,
                TenantName = company?.CompanyName ?? normalized,
                Status = "Unassigned",
                EffectiveStatus = "Unassigned",
                IsValid = false
            };
        }

        return MapTenantSubDto(company, sub);
    }

    public async Task<TenantSubscriptionDto> AssignTenantSubscriptionAsync(AssignTenantSubscriptionRequest req)
    {
        RoleGuard.EnsureSuperAdmin(tenantProvider);

        var normalizedTenant = TenantContextProvider.NormalizeTenant(req.TenantCode);
        var company = await masterDb.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.CompanyCode.ToLower() == normalizedTenant.ToLower())
            ?? throw new InvalidOperationException($"Tenant '{normalizedTenant}' does not exist.");

        var plan = await masterDb.SubscriptionPlans
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.SubscriptionPlanId == req.SubscriptionPlanId)
            ?? throw new InvalidOperationException("Selected subscription plan does not exist.");

        var allowedStatuses = new[] { "Active", "Suspended", "Expired", "Cancelled" };
        var status = allowedStatuses.FirstOrDefault(s => s.Equals(req.Status?.Trim(), StringComparison.OrdinalIgnoreCase))
                     ?? throw new ArgumentException("Invalid subscription status.");

        var startUtc = req.StartDate == default ? DateTime.UtcNow.Date : DateTime.SpecifyKind(req.StartDate, DateTimeKind.Utc);
        var endUtc = req.EndDate == default ? DateTime.UtcNow.Date.AddYears(1) : DateTime.SpecifyKind(req.EndDate, DateTimeKind.Utc);
        if (endUtc <= startUtc)
            endUtc = startUtc.AddDays(1);

        var actor = string.IsNullOrWhiteSpace(tenantProvider.CurrentActor) ? "SuperAdmin" : tenantProvider.CurrentActor;

        var existing = await masterDb.TenantSubscriptions
            .FirstOrDefaultAsync(s => s.TenantCode.ToLower() == company.CompanyCode.ToLower());

        if (existing is null)
        {
            existing = new TenantSubscription
            {
                TenantCode = company.CompanyCode,
                SubscriptionPlanId = plan.SubscriptionPlanId,
                Status = status,
                StartDate = startUtc,
                EndDate = endUtc,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = actor
            };
            masterDb.TenantSubscriptions.Add(existing);
        }
        else
        {
            existing.SubscriptionPlanId = plan.SubscriptionPlanId;
            existing.Status = status;
            existing.StartDate = startUtc;
            existing.EndDate = endUtc;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedBy = actor;
        }

        await masterDb.SaveChangesAsync();

        await TryWriteMasterAuditAsync(
            tenantCode: company.CompanyCode,
            entityType: "TenantSubscription",
            entityId: existing.TenantSubscriptionId,
            entityName: $"{company.CompanyCode} -> {plan.PlanName}",
            action: "Assigned",
            reason: $"Updated subscription to '{plan.PlanName}' ({status})");

        return await GetTenantSubscriptionAsync(company.CompanyCode);
    }

    public async Task<(bool IsAllowed, string? DenialReason, TenantSubscriptionDto? Subscription)> ValidateTenantAccessAsync(
        string tenantCode,
        string? requiredFeatureKey = null)
    {
        var dto = await GetTenantSubscriptionAsync(tenantCode);
        if (!dto.IsValid)
        {
            return (false, $"Tenant '{dto.TenantCode}' subscription is {dto.EffectiveStatus}. Please contact your Super Admin.", dto);
        }

        if (!string.IsNullOrWhiteSpace(requiredFeatureKey) &&
            !dto.EnabledFeatures.Contains(requiredFeatureKey, StringComparer.OrdinalIgnoreCase))
        {
            return (false, $"Your current plan ({dto.PlanName}) does not include '{requiredFeatureKey}'.", dto);
        }

        return (true, null, dto);
    }

    private async Task TryWriteMasterAuditAsync(
        string tenantCode,
        string entityType,
        int entityId,
        string entityName,
        string action,
        string reason)
    {
        try
        {
            await masterDb.Database.ExecuteSqlRawAsync(@"
                IF OBJECT_ID(N'[dbo].[AuditLogs]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[AuditLogs] (
                        [AuditLogId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        [TenantCode] NVARCHAR(50) NOT NULL,
                        [EntityType] NVARCHAR(100) NOT NULL,
                        [EntityId] INT NOT NULL,
                        [EntityName] NVARCHAR(200) NOT NULL DEFAULT '',
                        [Action] NVARCHAR(50) NOT NULL,
                        [Reason] NVARCHAR(500) NOT NULL DEFAULT '',
                        [PerformedBy] NVARCHAR(100) NOT NULL,
                        [ActorRole] NVARCHAR(50) NOT NULL,
                        [PerformedAt] DATETIME2 NOT NULL
                    );
                END");

            var actor = string.IsNullOrWhiteSpace(tenantProvider.CurrentActor) ? "SuperAdmin" : tenantProvider.CurrentActor;
            var role = string.IsNullOrWhiteSpace(tenantProvider.CurrentRole) ? "Super Admin" : tenantProvider.CurrentRole;

            masterDb.AuditLogs.Add(new AuditLog
            {
                TenantCode = tenantCode,
                EntityType = entityType,
                EntityId = entityId,
                EntityName = entityName,
                Action = action,
                Reason = reason,
                PerformedBy = actor,
                ActorRole = role,
                PerformedAt = DateTime.UtcNow
            });

            await masterDb.SaveChangesAsync();
        }
        catch
        {
            // Prevent audit logging schema differences from blocking subscription saves
        }
    }

    private static SubscriptionPlanDto MapPlanDto(SubscriptionPlan p) => new()
    {
        SubscriptionPlanId = p.SubscriptionPlanId,
        PlanCode = p.PlanCode,
        PlanName = p.PlanName,
        Description = p.Description,
        MonthlyPrice = p.MonthlyPrice,
        IsActive = p.IsActive,
        EnabledFeatures = p.Features
            .Where(f => f.IsEnabled)
            .Select(f => f.FeatureKey)
            .OrderBy(k => k)
            .ToList()
    };

    private static TenantSubscriptionDto MapTenantSubDto(Company? company, TenantSubscription s)
    {
        var now = DateTime.UtcNow;
        var isExpiredByDate = s.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) && s.EndDate < now;
        var effectiveStatus = isExpiredByDate ? "Expired" : s.Status;
        var isValid = s.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)
                      && !isExpiredByDate
                      && (s.SubscriptionPlan?.IsActive ?? false);

        return new TenantSubscriptionDto
        {
            TenantSubscriptionId = s.TenantSubscriptionId,
            TenantCode = s.TenantCode,
            TenantName = company?.CompanyName ?? s.TenantCode,
            SubscriptionPlanId = s.SubscriptionPlanId,
            PlanCode = s.SubscriptionPlan?.PlanCode ?? string.Empty,
            PlanName = s.SubscriptionPlan?.PlanName ?? string.Empty,
            Status = s.Status,
            EffectiveStatus = effectiveStatus,
            IsValid = isValid,
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            EnabledFeatures = s.SubscriptionPlan?.Features
                .Where(f => f.IsEnabled)
                .Select(f => f.FeatureKey)
                .OrderBy(k => k)
                .ToList() ?? new List<string>()
        };
    }
}