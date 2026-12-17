using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CRMCoffeeShop.api.Services
{
    public interface IRetentionService
    {
        Task<List<LoyaltyReward>> GetRewardsAsync();
        Task<LoyaltyReward> SaveRewardAsync(LoyaltyRewardRequest request, int? id = null);
        Task<RewardRedemptionDto> RedeemRewardAsync(RedeemRewardRequest request);
        Task<List<RewardRedemptionDto>> GetRedemptionHistoryAsync();
        Task<List<SegmentPromotionDto>> GetSegmentPromotionsAsync();
        Task<SegmentPromotionDto> CreateSegmentPromotionAsync(SegmentPromotionRequest request);
        Task<SegmentPromotionDto> UpdateSegmentPromotionAsync(int id, SegmentPromotionRequest request);
        Task<bool> ArchiveSegmentPromotionAsync(int id, string? reason = null);
        Task<List<BiCustomerDetailDto>> GetInactiveCustomersAsync();
        Task<SegmentPromotionDto> CreateReengagementCampaignAsync(SegmentPromotionRequest request);
        Task<List<RetentionCustomerDto>> GetRetentionCustomersAsync();
        Task<List<RetentionCatalogItemDto>> GetRetentionCatalogAsync();
        Task<IssueRewardResultDto> IssueRewardAsync(IssueRewardRequest request);
        Task<List<RewardAuditRecordDto>> GetRewardAuditAsync(
            string? search = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? reward = null,
            string? issuedBy = null);
    }

    public interface IReportsService
    {
        Task<ReportFilterOptionsDto> GetFilterOptionsAsync();
        Task<GeneratedReportDto> GenerateReportAsync(
            string reportType,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? customer = null,
            string? reward = null,
            string? activityType = null,
            string? status = null,
            string? issuedBy = null);
        Task<ReportDetailDto> GetReportRecordDetailsAsync(
            string reportType,
            string recordKey,
            DateTime? fromDate = null,
            DateTime? toDate = null);
    }

    public class RetentionService : IRetentionService
    {
        private readonly ITenantContextProvider _tenantProvider;
        private readonly IBiAnalyticsService _biService;
        private readonly ICustomerSegmentationService _segmentationService;
        private readonly IConfiguration _configuration;

        private sealed class RewardAuditSnapshot
        {
            public int CustomerId { get; set; }
            public string CustomerName { get; set; } = string.Empty;
            public int RewardId { get; set; }
            public string RewardType { get; set; } = string.Empty;
            public string RewardName { get; set; } = string.Empty;
            public string RewardDisplay { get; set; } = string.Empty;
            public int PointsUsed { get; set; }
            public string Status { get; set; } = "Issued";
        }

        public RetentionService(ITenantContextProvider tenantProvider, IBiAnalyticsService biService, ICustomerSegmentationService segmentationService, IConfiguration configuration)
        {
            _tenantProvider = tenantProvider;
            _biService = biService;
            _segmentationService = segmentationService;
            _configuration = configuration;
        }

        public async Task<List<LoyaltyReward>> GetRewardsAsync()
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            return await db.LoyaltyRewards.AsNoTracking()
                .OrderByDescending(r => r.IsActive)
                .ThenBy(r => r.PointsRequired)
                .ThenBy(r => r.RewardName)
                .ToListAsync();
        }

        public async Task<LoyaltyReward> SaveRewardAsync(LoyaltyRewardRequest request, int? id = null)
        {
            if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only Managers or Admins can manage loyalty rewards.");

            string normalizedName = request.RewardName.Trim();
            if (string.IsNullOrWhiteSpace(normalizedName))
                throw new ArgumentException("Reward name is required.");

            using var db = _tenantProvider.CreateActiveDbContext();
            bool isUpdate = id is > 0;

            bool duplicateExists = await db.LoyaltyRewards.AsNoTracking()
                .AnyAsync(r =>
                    r.RewardName.ToLower() == normalizedName.ToLower() &&
                    (!isUpdate || r.LoyaltyRewardId != id!.Value));

            if (duplicateExists)
                throw new InvalidOperationException($"A loyalty reward named '{normalizedName}' already exists. Please edit the existing record instead of creating a duplicate.");

            LoyaltyReward reward;
            string? previousValues = null;

            if (isUpdate)
            {
                reward = await db.LoyaltyRewards.FindAsync(id!.Value)
                         ?? throw new InvalidOperationException("Loyalty reward not found.");
                previousValues = JsonSerializer.Serialize(new
                {
                    reward.RewardName,
                    reward.Description,
                    reward.PointsRequired,
                    reward.RewardValueDisplay,
                    reward.IsActive
                });
                reward.RewardName = normalizedName;
                reward.Description = request.Description.Trim();
                reward.PointsRequired = request.PointsRequired;
                reward.RewardValueDisplay = request.RewardValueDisplay.Trim();
                reward.IsActive = request.IsActive;
                reward.UpdatedAt = DateTime.UtcNow;
                reward.IsSynced = false;
            }
            else
            {
                reward = new LoyaltyReward
                {
                    RewardName = normalizedName,
                    Description = request.Description.Trim(),
                    PointsRequired = request.PointsRequired,
                    RewardValueDisplay = request.RewardValueDisplay.Trim(),
                    IsActive = request.IsActive,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow,
                    IsSynced = false
                };
                db.LoyaltyRewards.Add(reward);
            }

            await db.SaveChangesAsync();

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "LoyaltyReward",
                EntityId = reward.LoyaltyRewardId,
                EntityName = Truncate(reward.RewardName, 200),
                Action = isUpdate ? "Updated" : "Created",
                Reason = Truncate($"{(isUpdate ? "Updated" : "Created")} loyalty reward ({reward.PointsRequired} pts -> {reward.RewardValueDisplay}) [{(reward.IsActive ? "Active" : "Inactive")}]", 500),
                PreviousValues = previousValues,
                UpdatedValues = JsonSerializer.Serialize(new
                {
                    reward.RewardName,
                    reward.Description,
                    reward.PointsRequired,
                    reward.RewardValueDisplay,
                    reward.IsActive
                }),
                PerformedBy = Truncate(_tenantProvider.CurrentActor, 100),
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            return reward;
        }

        public async Task<RewardRedemptionDto> RedeemRewardAsync(RedeemRewardRequest request)
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == request.CustomerId && !c.IsArchived)
                           ?? throw new InvalidOperationException("Active customer not found.");
            var reward = await db.LoyaltyRewards.FirstOrDefaultAsync(r => r.LoyaltyRewardId == request.LoyaltyRewardId && r.IsActive)
                         ?? throw new InvalidOperationException("Active loyalty reward not found.");

            if (customer.LoyaltyPoints < reward.PointsRequired)
                throw new InvalidOperationException($"{customer.FullName} only has {customer.LoyaltyPoints} pts (requires {reward.PointsRequired} pts).");

            customer.LoyaltyPoints -= reward.PointsRequired;
            customer.UpdatedAt = DateTime.UtcNow;
            customer.IsSynced = false;

            var redemption = new RewardRedemption
            {
                CustomerId = customer.CustomerId,
                LoyaltyRewardId = reward.LoyaltyRewardId,
                RewardName = reward.RewardName,
                PointsUsed = reward.PointsRequired,
                RedeemedAt = DateTime.UtcNow,
                RedeemedBy = _tenantProvider.CurrentActor,
                UpdatedAt = DateTime.UtcNow,
                IsSynced = false
            };

            db.RewardRedemptions.Add(redemption);
            await db.SaveChangesAsync();

            var snapshot = new RewardAuditSnapshot
            {
                CustomerId = customer.CustomerId,
                CustomerName = customer.FullName,
                RewardId = reward.LoyaltyRewardId,
                RewardType = "Loyalty Reward",
                RewardName = reward.RewardName,
                RewardDisplay = reward.RewardValueDisplay,
                PointsUsed = reward.PointsRequired,
                Status = "Redeemed"
            };

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "RewardIssuance",
                EntityId = redemption.RewardRedemptionId,
                EntityName = Truncate(reward.RewardName, 200),
                Action = "Redeemed",
                Reason = Truncate($"Redeemed {reward.PointsRequired} pts (Remaining balance: {customer.LoyaltyPoints} pts)", 500),
                PreviousValues = $"LoyaltyReward:{reward.LoyaltyRewardId}|Customer:{customer.CustomerId}",
                UpdatedValues = JsonSerializer.Serialize(snapshot),
                PerformedBy = Truncate(_tenantProvider.CurrentActor, 100),
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = redemption.RedeemedAt
            });

            await db.SaveChangesAsync();

            return new RewardRedemptionDto
            {
                RewardRedemptionId = redemption.RewardRedemptionId,
                CustomerId = customer.CustomerId,
                CustomerName = customer.FullName,
                LoyaltyRewardId = reward.LoyaltyRewardId,
                RewardName = reward.RewardName,
                PointsUsed = redemption.PointsUsed,
                RedeemedAt = redemption.RedeemedAt,
                RedeemedBy = redemption.RedeemedBy
            };
        }

        public async Task<List<RewardRedemptionDto>> GetRedemptionHistoryAsync()
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            var redemptions = await db.RewardRedemptions.AsNoTracking()
                .Include(x => x.Customer)
                .OrderByDescending(x => x.RedeemedAt)
                .ToListAsync();

            return redemptions.Select(x => new RewardRedemptionDto
            {
                RewardRedemptionId = x.RewardRedemptionId,
                CustomerId = x.CustomerId,
                CustomerName = x.Customer != null ? x.Customer.FullName : $"Customer #{x.CustomerId}",
                LoyaltyRewardId = x.LoyaltyRewardId,
                RewardName = x.RewardName,
                PointsUsed = x.PointsUsed,
                RedeemedAt = x.RedeemedAt,
                RedeemedBy = x.RedeemedBy
            }).ToList();
        }

        public async Task<List<SegmentPromotionDto>> GetSegmentPromotionsAsync()
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            var promos = await db.Promotions.AsNoTracking()
                .Where(p => !p.IsArchived)
                .Include(p => p.Assignments)
                .ThenInclude(a => a.Customer)
                .OrderByDescending(p => p.IsActive)
                .ThenByDescending(p => p.StartDate)
                .ToListAsync();

            var purchases = await db.Purchases.AsNoTracking()
                .Where(p => !p.IsArchived)
                .ToListAsync();

            var today = DateTime.UtcNow.AddHours(8).Date;
            var result = new List<SegmentPromotionDto>();

            foreach (var p in promos)
            {
                string status = ComputePromotionStatus(p, today);

                var participants = new List<PromotionParticipantDto>();
                int converted = 0;

                foreach (var a in p.Assignments.OrderByDescending(x => x.AssignedAt))
                {
                    var subsequentPurchase = purchases
                        .Where(pur => pur.CustomerId == a.CustomerId && pur.PurchaseDate >= a.AssignedAt)
                        .OrderBy(pur => pur.PurchaseDate)
                        .FirstOrDefault();

                    bool purchasedAfter = a.HasPurchasedAfter || subsequentPurchase != null;
                    if (purchasedAfter) converted++;

                    participants.Add(new PromotionParticipantDto
                    {
                        CustomerId = a.CustomerId,
                        CustomerName = a.Customer?.FullName ?? $"Customer #{a.CustomerId}",
                        EmailAddress = a.Customer?.EmailAddress ?? string.Empty,
                        AssignedAt = a.AssignedAt,
                        HasPurchasedAfter = purchasedAfter,
                        ResultingPurchaseDate = a.ResultingPurchaseDate ?? subsequentPurchase?.PurchaseDate
                    });
                }

                int totalTargeted = participants.Count;
                decimal convRate = totalTargeted > 0
                    ? Math.Round((decimal)converted / totalTargeted * 100m, 1)
                    : 0m;

                result.Add(new SegmentPromotionDto
                {
                    PromotionId = p.PromotionId,
                    PromoName = p.PromoName,
                    Description = p.Description,
                    ReasonForCreation = p.ReasonForCreation,
                    SupportingEvidence = p.SupportingEvidence,
                    StrategicObjective = p.StrategicObjective,
                    DiscountDisplay = p.DiscountDisplay,
                    DiscountPercent = p.DiscountPercent,
                    TargetSegment = string.IsNullOrWhiteSpace(p.TargetSegment) ? "All" : p.TargetSegment,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    IsActive = p.IsActive,
                    ComputedStatus = status,
                    TargetedCustomerCount = totalTargeted,
                    ConvertedPurchaseCount = converted,
                    ConversionRatePercent = convRate,
                    Participants = participants
                });
            }

            return result;
        }

        public async Task<SegmentPromotionDto> CreateSegmentPromotionAsync(SegmentPromotionRequest request)
        {
            if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only Managers or Admins can create customer promotions.");
            if (request.EndDate.Date < request.StartDate.Date)
                throw new ArgumentException("End date cannot be earlier than start date.");

            string normalizedName = request.PromoName.Trim();
            if (string.IsNullOrWhiteSpace(normalizedName))
                throw new ArgumentException("Promotion name is required.");

            using var db = _tenantProvider.CreateActiveDbContext();

            bool duplicateExists = await db.Promotions.AsNoTracking()
                .AnyAsync(p => !p.IsArchived && p.PromoName.ToLower() == normalizedName.ToLower());

            if (duplicateExists)
                throw new InvalidOperationException($"A promotion named '{normalizedName}' already exists. Please edit the existing promotion instead of creating a duplicate.");

            var promo = new Promotion
            {
                PromoName = normalizedName,
                Description = request.Description.Trim(),
                ReasonForCreation = request.ReasonForCreation.Trim(),
                SupportingEvidence = request.SupportingEvidence.Trim(),
                StrategicObjective = string.IsNullOrWhiteSpace(request.StrategicObjective) ? null : request.StrategicObjective.Trim(),
                DiscountDisplay = request.DiscountDisplay.Trim(),
                DiscountPercent = request.DiscountPercent,
                TargetSegment = string.IsNullOrWhiteSpace(request.TargetSegment) ? "All" : request.TargetSegment.Trim(),
                StartDate = request.StartDate.Date,
                EndDate = request.EndDate.Date,
                IsActive = request.IsActive,
                UpdatedAt = DateTime.UtcNow,
                IsSynced = false
            };

            if (request.SpecificCustomerIds is { Count: > 0 })
            {
                var validCustomerIds = await db.Customers
                    .Where(c => !c.IsArchived && request.SpecificCustomerIds.Contains(c.CustomerId))
                    .Select(c => c.CustomerId)
                    .ToListAsync();

                foreach (var custId in validCustomerIds.Distinct())
                {
                    promo.Assignments.Add(new PromotionAssignment
                    {
                        CustomerId = custId,
                        AssignedAt = DateTime.UtcNow,
                        AssignedBy = _tenantProvider.CurrentActor,
                        UpdatedAt = DateTime.UtcNow,
                        IsSynced = false
                    });
                }
            }

            db.Promotions.Add(promo);
            await db.SaveChangesAsync();

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "Promotion",
                EntityId = promo.PromotionId,
                EntityName = Truncate(promo.PromoName, 200),
                Action = "Created",
                Reason = Truncate($"Created promotion '{promo.PromoName}' ({promo.DiscountDisplay}) for segment '{promo.TargetSegment}' [{ComputePromotionStatus(promo, DateTime.UtcNow.AddHours(8).Date)}]", 500),
                UpdatedValues = JsonSerializer.Serialize(new
                {
                    promo.PromoName,
                    promo.Description,
                    promo.ReasonForCreation,
                    promo.SupportingEvidence,
                    promo.StrategicObjective,
                    promo.DiscountDisplay,
                    promo.DiscountPercent,
                    promo.TargetSegment,
                    promo.StartDate,
                    promo.EndDate,
                    promo.IsActive,
                    AssignedCustomerCount = promo.Assignments.Count
                }),
                PerformedBy = Truncate(_tenantProvider.CurrentActor, 100),
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return (await GetSegmentPromotionsAsync()).First(x => x.PromotionId == promo.PromotionId);
        }

        public async Task<SegmentPromotionDto> UpdateSegmentPromotionAsync(int id, SegmentPromotionRequest request)
        {
            if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only Managers or Admins can update promotions.");
            if (request.EndDate.Date < request.StartDate.Date)
                throw new ArgumentException("End date cannot be earlier than start date.");

            string normalizedName = request.PromoName.Trim();
            if (string.IsNullOrWhiteSpace(normalizedName))
                throw new ArgumentException("Promotion name is required.");

            using var db = _tenantProvider.CreateActiveDbContext();
            var promo = await db.Promotions.FirstOrDefaultAsync(p => p.PromotionId == id && !p.IsArchived)
                        ?? throw new InvalidOperationException("Promotion not found.");

            bool duplicateExists = await db.Promotions.AsNoTracking()
                .AnyAsync(p => !p.IsArchived && p.PromotionId != id && p.PromoName.ToLower() == normalizedName.ToLower());

            if (duplicateExists)
                throw new InvalidOperationException($"Another promotion named '{normalizedName}' already exists.");

            string prevStatus = ComputePromotionStatus(promo, DateTime.UtcNow.AddHours(8).Date);
            string previousValues = JsonSerializer.Serialize(new
            {
                promo.PromoName,
                promo.Description,
                promo.ReasonForCreation,
                promo.SupportingEvidence,
                promo.StrategicObjective,
                promo.DiscountDisplay,
                promo.DiscountPercent,
                promo.TargetSegment,
                promo.StartDate,
                promo.EndDate,
                promo.IsActive,
                Status = prevStatus
            });

            promo.PromoName = normalizedName;
            promo.Description = request.Description.Trim();
            promo.ReasonForCreation = request.ReasonForCreation.Trim();
            promo.SupportingEvidence = request.SupportingEvidence.Trim();
            if (!string.IsNullOrWhiteSpace(request.StrategicObjective))
                promo.StrategicObjective = request.StrategicObjective.Trim();
            promo.DiscountDisplay = request.DiscountDisplay.Trim();
            promo.DiscountPercent = request.DiscountPercent;
            promo.TargetSegment = string.IsNullOrWhiteSpace(request.TargetSegment) ? promo.TargetSegment : request.TargetSegment.Trim();
            promo.StartDate = request.StartDate.Date;
            promo.EndDate = request.EndDate.Date;
            promo.IsActive = request.IsActive;
            promo.UpdatedAt = DateTime.UtcNow;
            promo.IsSynced = false;

            var existingAssignments = await db.PromotionAssignments
                .Where(a => a.PromotionId == promo.PromotionId)
                .ToListAsync();
            db.PromotionAssignments.RemoveRange(existingAssignments);

            var requestedIds = (request.SpecificCustomerIds ?? new List<int>()).Distinct().ToList();
            if (requestedIds.Count > 0)
            {
                var validIds = await db.Customers
                    .Where(c => !c.IsArchived && requestedIds.Contains(c.CustomerId))
                    .Select(c => c.CustomerId)
                    .ToListAsync();
                foreach (var customerId in validIds)
                {
                    db.PromotionAssignments.Add(new PromotionAssignment
                    {
                        PromotionId = promo.PromotionId,
                        CustomerId = customerId,
                        AssignedAt = DateTime.UtcNow,
                        AssignedBy = _tenantProvider.CurrentActor,
                        UpdatedAt = DateTime.UtcNow,
                        IsSynced = false
                    });
                }
            }

            string newStatus = ComputePromotionStatus(promo, DateTime.UtcNow.AddHours(8).Date);

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "Promotion",
                EntityId = promo.PromotionId,
                EntityName = Truncate(promo.PromoName, 200),
                Action = "Updated",
                Reason = Truncate($"Updated promotion '{promo.PromoName}' ({prevStatus} -> {newStatus})", 500),
                PreviousValues = previousValues,
                UpdatedValues = JsonSerializer.Serialize(new
                {
                    promo.PromoName,
                    promo.Description,
                    promo.ReasonForCreation,
                    promo.SupportingEvidence,
                    promo.StrategicObjective,
                    promo.DiscountDisplay,
                    promo.DiscountPercent,
                    promo.TargetSegment,
                    promo.StartDate,
                    promo.EndDate,
                    promo.IsActive,
                    Status = newStatus
                }),
                PerformedBy = Truncate(_tenantProvider.CurrentActor, 100),
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return (await GetSegmentPromotionsAsync()).First(x => x.PromotionId == promo.PromotionId);
        }

        public async Task<bool> ArchiveSegmentPromotionAsync(int id, string? reason = null)
        {
            if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only Managers or Admins can archive promotions.");

            using var db = _tenantProvider.CreateActiveDbContext();
            var promotion = await db.Promotions.FirstOrDefaultAsync(p => p.PromotionId == id && !p.IsArchived);
            if (promotion is null) return false;

            var previousValues = JsonSerializer.Serialize(new
            {
                promotion.PromoName,
                promotion.IsActive,
                promotion.IsArchived,
                promotion.StartDate,
                promotion.EndDate,
                promotion.TargetSegment,
                promotion.DiscountPercent
            });

            promotion.IsArchived = true;
            promotion.IsActive = false;
            promotion.ArchivedAt = DateTime.UtcNow;
            promotion.ArchiveReason = string.IsNullOrWhiteSpace(reason) ? "Archived by manager." : reason.Trim();
            promotion.UpdatedAt = DateTime.UtcNow;
            promotion.IsSynced = false;

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "Promotion",
                EntityId = promotion.PromotionId,
                EntityName = Truncate(promotion.PromoName, 200),
                Action = "Archived",
                Reason = Truncate(promotion.ArchiveReason, 500),
                PreviousValues = previousValues,
                UpdatedValues = JsonSerializer.Serialize(new
                {
                    promotion.PromoName,
                    promotion.IsActive,
                    promotion.IsArchived,
                    promotion.ArchivedAt,
                    promotion.ArchiveReason
                }),
                PerformedBy = Truncate(_tenantProvider.CurrentActor, 100),
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow,
                SyncId = Guid.NewGuid()
            });
            await db.SaveChangesAsync();
            return true;
        }

        public async Task<List<BiCustomerDetailDto>> GetInactiveCustomersAsync()
        {
            var dash = await _biService.GetComprehensiveDashboardAsync();
            return dash.InactiveCustomerDetails;
        }

        public async Task<SegmentPromotionDto> CreateReengagementCampaignAsync(SegmentPromotionRequest request)
        {
            request.TargetSegment = "Inactive";
            return await CreateSegmentPromotionAsync(request);
        }

        public async Task<List<RetentionCustomerDto>> GetRetentionCustomersAsync()
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            var now = DateTime.UtcNow;
            int inactiveThreshold = await _biService.GetInactivityThresholdAsync();
            var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var monthEnd = monthStart.AddMonths(1);

            var customers = await db.Customers.AsNoTracking()
                .Where(c => !c.IsArchived)
                .OrderBy(c => c.FirstName).ThenBy(c => c.LastName)
                .ToListAsync();

            var purchaseStats = await db.Purchases.AsNoTracking()
                .Where(p => !p.IsArchived)
                .Include(p => p.PurchaseItems)
                .ToListAsync();

            var byCustomer = purchaseStats
                .GroupBy(p => p.CustomerId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var segmentationOptions = _configuration.GetSection("CustomerSegmentation").Get<CustomerSegmentationOptions>()
                ?? new CustomerSegmentationOptions();
            var profiles = customers.Select(c =>
            {
                byCustomer.TryGetValue(c.CustomerId, out var customerPurchases);
                customerPurchases ??= new List<Purchase>();
                return new CustomerPurchaseProfile
                {
                    CustomerId = c.CustomerId,
                    CreatedAt = DateTime.SpecifyKind(c.CreatedAt, DateTimeKind.Utc),
                    PurchaseDates = customerPurchases.Select(p => p.PurchaseDate).ToArray(),
                    TotalSpent = customerPurchases.Sum(p => p.TotalAmount)
                };
            }).ToList();
            var segments = _segmentationService.Classify(profiles, now, inactiveThreshold, segmentationOptions);

            var assignmentCounts = await db.PromotionAssignments.AsNoTracking()
                .GroupBy(a => a.CustomerId)
                .Select(g => new { CustomerId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Count);
            var redemptionCounts = await db.RewardRedemptions.AsNoTracking()
                .GroupBy(r => r.CustomerId)
                .Select(g => new { CustomerId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Count);

            var list = new List<RetentionCustomerDto>();
            foreach (var c in customers)
            {
                byCustomer.TryGetValue(c.CustomerId, out var custPurchases);
                custPurchases ??= new List<Purchase>();
                segments.TryGetValue(c.CustomerId, out var classification);

                int visitCount = custPurchases.Count;
                decimal totalSpent = custPurchases.Sum(p => p.TotalAmount);
                DateTime? lastPurchase = custPurchases.Count > 0 ? custPurchases.Max(p => p.PurchaseDate) : null;
                int daysSinceLast = classification?.DaysSinceLastPurchase ?? -1;
                int monthlyItems = custPurchases
                    .Where(p => p.PurchaseDate >= monthStart && p.PurchaseDate < monthEnd)
                    .Sum(p => p.PurchaseItems.Count > 0 ? p.PurchaseItems.Sum(i => i.Quantity) : 1);

                assignmentCounts.TryGetValue(c.CustomerId, out int promoCount);
                redemptionCounts.TryGetValue(c.CustomerId, out int rewardCount);
                list.Add(new RetentionCustomerDto
                {
                    CustomerId = c.CustomerId,
                    FullName = c.FullName,
                    Email = c.EmailAddress,
                    LoyaltyPoints = c.LoyaltyPoints,
                    VisitCount = visitCount,
                    TotalSpent = totalSpent,
                    MonthlyCoffeeCount = monthlyItems,
                    QualifyingMonthLabel = now.ToString("MMM yyyy"),
                    LastPurchaseDate = lastPurchase,
                    DaysSinceLastPurchase = daysSinceLast,
                    IsLoyalVip = classification?.IsHighValue == true,
                    IsInactive = classification?.IsInactive == true,
                    IsFrequent = classification?.IsFrequent == true,
                    RecentPurchaseCount = classification?.RecentPurchaseCount ?? 0,
                    AverageDaysBetweenPurchases = classification?.AverageDaysBetweenPurchases,
                    SegmentTag = classification?.Segment ?? "New",
                    RewardsReceivedCount = promoCount + rewardCount
                });
            }

            return list;
        }

        public async Task<List<RetentionCatalogItemDto>> GetRetentionCatalogAsync()
        {
            var promos = await GetSegmentPromotionsAsync();
            var rewards = await GetRewardsAsync();

            using var db = _tenantProvider.CreateActiveDbContext();
            var redemptionCounts = await db.RewardRedemptions.AsNoTracking()
                .GroupBy(r => r.LoyaltyRewardId)
                .Select(g => new { RewardId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.RewardId, x => x.Count);

            var catalog = new List<RetentionCatalogItemDto>();

            foreach (var p in promos)
            {
                bool isUsable = string.Equals(p.ComputedStatus, "Active", StringComparison.OrdinalIgnoreCase);
                catalog.Add(new RetentionCatalogItemDto
                {
                    SourceType = "Promotion",
                    ItemId = p.PromotionId,
                    Name = p.PromoName,
                    Description = p.Description,
                    OfferDisplay = p.DiscountDisplay,
                    TargetSegment = p.TargetSegment,
                    PointsRequired = 0,
                    DiscountPercent = p.DiscountPercent,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    IsActive = p.IsActive,
                    ComputedStatus = p.ComputedStatus,
                    IsUsable = isUsable,
                    IssuedCount = p.TargetedCustomerCount,
                    ConvertedCount = p.ConvertedPurchaseCount,
                    ConversionRatePercent = p.ConversionRatePercent
                });
            }

            foreach (var r in rewards)
            {
                redemptionCounts.TryGetValue(r.LoyaltyRewardId, out int issuedCount);
                string status = r.IsActive ? "Active" : "Inactive";
                catalog.Add(new RetentionCatalogItemDto
                {
                    SourceType = "LoyaltyReward",
                    ItemId = r.LoyaltyRewardId,
                    Name = r.RewardName,
                    Description = r.Description,
                    OfferDisplay = $"{r.RewardValueDisplay} ({r.PointsRequired} pts)",
                    TargetSegment = "Loyalty Members",
                    PointsRequired = r.PointsRequired,
                    DiscountPercent = 0,
                    StartDate = r.CreatedAt,
                    EndDate = null,
                    IsActive = r.IsActive,
                    ComputedStatus = status,
                    IsUsable = r.IsActive,
                    IssuedCount = issuedCount,
                    ConvertedCount = issuedCount,
                    ConversionRatePercent = issuedCount > 0 ? 100m : 0m
                });
            }

            return catalog
                .OrderByDescending(x => x.IsUsable)
                .ThenBy(x => x.ComputedStatus)
                .ThenBy(x => x.Name)
                .ToList();
        }

        public async Task<IssueRewardResultDto> IssueRewardAsync(IssueRewardRequest request)
        {
            if (_tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("You do not have permission to issue rewards.");

            string reason = request.Reason?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("Reason is required before sending a reward.");

            var distinctCustomerIds = (request.CustomerIds ?? new List<int>()).Where(id => id > 0).Distinct().ToList();
            if (distinctCustomerIds.Count == 0)
                throw new ArgumentException("Please select at least one customer.");

            using var db = _tenantProvider.CreateActiveDbContext();
            var customers = await db.Customers
                .Where(c => !c.IsArchived && distinctCustomerIds.Contains(c.CustomerId))
                .ToListAsync();

            if (customers.Count == 0)
                throw new InvalidOperationException("No active customers were found for the selected recipients.");

            var now = DateTime.UtcNow;
            var today = now.AddHours(8).Date;
            var actor = Truncate(_tenantProvider.CurrentActor, 100);
            var role = _tenantProvider.CurrentRole;
            var tenant = _tenantProvider.CurrentTenant;

            var createdAuditRecords = new List<RewardAuditRecordDto>();
            string rewardName;

            if (request.SourceType.Equals("LoyaltyReward", StringComparison.OrdinalIgnoreCase))
            {
                var reward = await db.LoyaltyRewards.FirstOrDefaultAsync(r => r.LoyaltyRewardId == request.ItemId)
                             ?? throw new InvalidOperationException("Selected loyalty reward does not exist.");

                if (!reward.IsActive)
                    throw new InvalidOperationException($"Loyalty reward '{reward.RewardName}' is inactive and cannot be issued.");

                rewardName = reward.RewardName;

                foreach (var cust in customers)
                {
                    var redemption = new RewardRedemption
                    {
                        CustomerId = cust.CustomerId,
                        LoyaltyRewardId = reward.LoyaltyRewardId,
                        RewardName = reward.RewardName,
                        PointsUsed = 0,
                        RedeemedAt = now,
                        RedeemedBy = actor,
                        UpdatedAt = now,
                        IsSynced = false
                    };
                    db.RewardRedemptions.Add(redemption);
                    await db.SaveChangesAsync();

                    var snapshot = new RewardAuditSnapshot
                    {
                        CustomerId = cust.CustomerId,
                        CustomerName = cust.FullName,
                        RewardId = reward.LoyaltyRewardId,
                        RewardType = "Loyalty Reward",
                        RewardName = reward.RewardName,
                        RewardDisplay = reward.RewardValueDisplay,
                        PointsUsed = 0,
                        Status = "Issued"
                    };

                    var audit = new AuditLog
                    {
                        TenantCode = tenant,
                        EntityType = "RewardIssuance",
                        EntityId = redemption.RewardRedemptionId,
                        EntityName = Truncate(reward.RewardName, 200),
                        Action = "RewardIssued",
                        Reason = Truncate(reason, 500),
                        PreviousValues = $"LoyaltyReward:{reward.LoyaltyRewardId}|Customer:{cust.CustomerId}",
                        UpdatedValues = JsonSerializer.Serialize(snapshot),
                        PerformedBy = actor,
                        ActorRole = role,
                        PerformedAt = now
                    };
                    db.AuditLogs.Add(audit);
                    await db.SaveChangesAsync();

                    createdAuditRecords.Add(new RewardAuditRecordDto
                    {
                        AuditLogId = audit.AuditLogId,
                        CustomerId = cust.CustomerId,
                        CustomerName = cust.FullName,
                        RewardId = reward.LoyaltyRewardId,
                        RewardType = "Loyalty Reward",
                        RewardName = reward.RewardName,
                        RewardDisplay = reward.RewardValueDisplay,
                        Reason = audit.Reason,
                        IssuedAt = audit.PerformedAt,
                        IssuedBy = audit.PerformedBy,
                        ActorRole = audit.ActorRole,
                        Status = "Issued"
                    });
                }
            }
            else
            {
                var promo = await db.Promotions.FirstOrDefaultAsync(p => p.PromotionId == request.ItemId && !p.IsArchived)
                            ?? throw new InvalidOperationException("Selected promotion does not exist.");

                string promoStatus = ComputePromotionStatus(promo, today);
                if (!string.Equals(promoStatus, "Active", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"Promotion '{promo.PromoName}' is {promoStatus} and cannot be issued.");

                rewardName = promo.PromoName;

                foreach (var cust in customers)
                {
                    var assignment = new PromotionAssignment
                    {
                        PromotionId = promo.PromotionId,
                        CustomerId = cust.CustomerId,
                        AssignedAt = now,
                        AssignedBy = actor,
                        UpdatedAt = now,
                        IsSynced = false
                    };
                    db.PromotionAssignments.Add(assignment);
                    await db.SaveChangesAsync();

                    var snapshot = new RewardAuditSnapshot
                    {
                        CustomerId = cust.CustomerId,
                        CustomerName = cust.FullName,
                        RewardId = promo.PromotionId,
                        RewardType = "Promotion",
                        RewardName = promo.PromoName,
                        RewardDisplay = promo.DiscountDisplay,
                        PointsUsed = 0,
                        Status = "Issued"
                    };

                    var audit = new AuditLog
                    {
                        TenantCode = tenant,
                        EntityType = "RewardIssuance",
                        EntityId = assignment.PromotionAssignmentId,
                        EntityName = Truncate(promo.PromoName, 200),
                        Action = "RewardIssued",
                        Reason = Truncate(reason, 500),
                        PreviousValues = $"Promotion:{promo.PromotionId}|Customer:{cust.CustomerId}",
                        UpdatedValues = JsonSerializer.Serialize(snapshot),
                        PerformedBy = actor,
                        ActorRole = role,
                        PerformedAt = now
                    };
                    db.AuditLogs.Add(audit);
                    await db.SaveChangesAsync();

                    createdAuditRecords.Add(new RewardAuditRecordDto
                    {
                        AuditLogId = audit.AuditLogId,
                        CustomerId = cust.CustomerId,
                        CustomerName = cust.FullName,
                        RewardId = promo.PromotionId,
                        RewardType = "Promotion",
                        RewardName = promo.PromoName,
                        RewardDisplay = promo.DiscountDisplay,
                        Reason = audit.Reason,
                        IssuedAt = audit.PerformedAt,
                        IssuedBy = audit.PerformedBy,
                        ActorRole = audit.ActorRole,
                        Status = "Issued"
                    });
                }
            }

            return new IssueRewardResultDto
            {
                IssuedCount = createdAuditRecords.Count,
                RewardName = rewardName,
                Message = $"Successfully issued '{rewardName}' to {createdAuditRecords.Count} customer(s) and recorded in the reward audit log.",
                Records = createdAuditRecords
            };
        }

        public async Task<List<RewardAuditRecordDto>> GetRewardAuditAsync(
            string? search = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? reward = null,
            string? issuedBy = null)
        {
            using var db = _tenantProvider.CreateActiveDbContext();

            var auditLogs = await db.AuditLogs.AsNoTracking()
                .Where(a => a.EntityType == "RewardIssuance" || a.EntityType == "LoyaltyReward" || a.EntityType == "Promotion")
                .OrderByDescending(a => a.PerformedAt)
                .ToListAsync();

            var records = new List<RewardAuditRecordDto>();
            var auditedAssignmentIds = new HashSet<int>();
            var auditedRedemptionIds = new HashSet<int>();

            foreach (var log in auditLogs)
            {
                if ((log.EntityType == "LoyaltyReward" || log.EntityType == "Promotion") && log.Action != "Redeemed")
                {
                    records.Add(new RewardAuditRecordDto
                    {
                        AuditLogId = log.AuditLogId,
                        CustomerId = 0,
                        CustomerName = "—",
                        RewardId = log.EntityId,
                        RewardType = log.EntityType == "Promotion" ? "Promotion" : "Loyalty Reward",
                        RewardName = log.EntityName,
                        RewardDisplay = string.Empty,
                        Reason = log.Reason,
                        Action = log.Action,
                        PreviousValues = log.PreviousValues,
                        UpdatedValues = log.UpdatedValues,
                        IssuedAt = log.PerformedAt,
                        IssuedBy = log.PerformedBy,
                        ActorRole = log.ActorRole,
                        Status = log.Action
                    });
                    continue;
                }

                RewardAuditSnapshot? snap = null;
                if (!string.IsNullOrWhiteSpace(log.UpdatedValues))
                {
                    try { snap = JsonSerializer.Deserialize<RewardAuditSnapshot>(log.UpdatedValues); }
                    catch { snap = null; }
                }

                if (snap != null)
                {
                    if (snap.RewardType.Equals("Promotion", StringComparison.OrdinalIgnoreCase))
                        auditedAssignmentIds.Add(log.EntityId);
                    else
                        auditedRedemptionIds.Add(log.EntityId);

                    records.Add(new RewardAuditRecordDto
                    {
                        AuditLogId = log.AuditLogId,
                        CustomerId = snap.CustomerId,
                        CustomerName = string.IsNullOrWhiteSpace(snap.CustomerName) ? $"Customer #{snap.CustomerId}" : snap.CustomerName,
                        RewardId = snap.RewardId,
                        RewardType = string.IsNullOrWhiteSpace(snap.RewardType) ? "Reward" : snap.RewardType,
                        RewardName = string.IsNullOrWhiteSpace(snap.RewardName) ? log.EntityName : snap.RewardName,
                        RewardDisplay = snap.RewardDisplay,
                        Reason = log.Reason,
                        Action = log.Action,
                        PreviousValues = log.PreviousValues,
                        UpdatedValues = log.UpdatedValues,
                        IssuedAt = log.PerformedAt,
                        IssuedBy = log.PerformedBy,
                        ActorRole = log.ActorRole,
                        Status = string.IsNullOrWhiteSpace(snap.Status) ? "Issued" : snap.Status
                    });
                }
                else
                {
                    string rewardName = log.EntityName;
                    string customerName = "Customer";
                    int arrowIdx = log.EntityName.IndexOf("->", StringComparison.Ordinal);
                    if (arrowIdx > 0)
                    {
                        rewardName = log.EntityName[..arrowIdx].Trim();
                        customerName = log.EntityName[(arrowIdx + 2)..].Trim();
                    }

                    records.Add(new RewardAuditRecordDto
                    {
                        AuditLogId = log.AuditLogId,
                        CustomerId = 0,
                        CustomerName = customerName,
                        RewardId = log.EntityId,
                        RewardType = "Loyalty Reward",
                        RewardName = rewardName,
                        RewardDisplay = string.Empty,
                        Reason = log.Reason,
                        Action = log.Action,
                        PreviousValues = log.PreviousValues,
                        UpdatedValues = log.UpdatedValues,
                        IssuedAt = log.PerformedAt,
                        IssuedBy = log.PerformedBy,
                        ActorRole = log.ActorRole,
                        Status = log.Action == "Redeemed" ? "Redeemed" : "Issued"
                    });
                }
            }

            var historicalAssignments = await db.PromotionAssignments.AsNoTracking()
                .Include(a => a.Customer)
                .Include(a => a.Promotion)
                .OrderByDescending(a => a.AssignedAt)
                .ToListAsync();

            foreach (var a in historicalAssignments)
            {
                if (auditedAssignmentIds.Contains(a.PromotionAssignmentId))
                    continue;

                records.Add(new RewardAuditRecordDto
                {
                    AuditLogId = 0,
                    CustomerId = a.CustomerId,
                    CustomerName = a.Customer?.FullName ?? $"Customer #{a.CustomerId}",
                    RewardId = a.PromotionId,
                    RewardType = "Promotion",
                    RewardName = a.Promotion?.PromoName ?? $"Promotion #{a.PromotionId}",
                    RewardDisplay = a.Promotion?.DiscountDisplay ?? string.Empty,
                    Reason = $"Assigned via {(a.Promotion?.TargetSegment ?? "segment")} promotion campaign",
                    Action = "Assigned",
                    IssuedAt = a.AssignedAt,
                    IssuedBy = string.IsNullOrWhiteSpace(a.AssignedBy) ? "System" : a.AssignedBy,
                    ActorRole = "Manager",
                    Status = a.HasPurchasedAfter ? "Converted" : "Issued"
                });
            }

            var historicalRedemptions = await db.RewardRedemptions.AsNoTracking()
                .Include(r => r.Customer)
                .Include(r => r.LoyaltyReward)
                .OrderByDescending(r => r.RedeemedAt)
                .ToListAsync();

            foreach (var r in historicalRedemptions)
            {
                if (auditedRedemptionIds.Contains(r.RewardRedemptionId))
                    continue;

                records.Add(new RewardAuditRecordDto
                {
                    AuditLogId = 0,
                    CustomerId = r.CustomerId,
                    CustomerName = r.Customer?.FullName ?? $"Customer #{r.CustomerId}",
                    RewardId = r.LoyaltyRewardId,
                    RewardType = "Loyalty Reward",
                    RewardName = !string.IsNullOrWhiteSpace(r.RewardName)
                        ? r.RewardName
                        : (r.LoyaltyReward?.RewardName ?? $"Reward #{r.LoyaltyRewardId}"),
                    RewardDisplay = r.LoyaltyReward?.RewardValueDisplay ?? string.Empty,
                    Reason = r.PointsUsed > 0
                        ? $"Points redemption ({r.PointsUsed} pts)"
                        : "Loyalty reward issued",
                    Action = r.PointsUsed > 0 ? "Redeemed" : "Issued",
                    IssuedAt = r.RedeemedAt,
                    IssuedBy = string.IsNullOrWhiteSpace(r.RedeemedBy) ? "System" : r.RedeemedBy,
                    ActorRole = "Manager",
                    Status = r.PointsUsed > 0 ? "Redeemed" : "Issued"
                });
            }

            IEnumerable<RewardAuditRecordDto> query = records;

            if (fromDate.HasValue)
            {
                var start = fromDate.Value.Date;
                query = query.Where(x => x.IssuedAt.ToLocalTime().Date >= start || x.IssuedAt.Date >= start);
            }

            if (toDate.HasValue)
            {
                var end = toDate.Value.Date;
                query = query.Where(x => x.IssuedAt.ToLocalTime().Date <= end || x.IssuedAt.Date <= end);
            }

            if (!string.IsNullOrWhiteSpace(reward) && !reward.Equals("All", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => x.RewardName.Contains(reward.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(issuedBy) && !issuedBy.Equals("All", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => x.IssuedBy.Equals(issuedBy.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(search))
            {
                string q = search.Trim();
                query = query.Where(x =>
                    x.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    x.RewardName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    x.Reason.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    x.Action.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (x.PreviousValues?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (x.UpdatedValues?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    x.IssuedBy.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    x.RewardType.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            return query.OrderByDescending(x => x.IssuedAt).ToList();
        }

        internal static string ComputePromotionStatus(Promotion p, DateTime today)
        {
            if (p.IsArchived) return "Archived";
            if (!p.IsActive) return "Inactive";
            if (p.EndDate.Date < today) return "Expired";
            if (p.StartDate.Date > today) return "Scheduled";
            return "Active";
        }

        internal static string Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Length <= maxLength ? value : value[..maxLength];
        }
    }

    public class ReportsService : IReportsService
    {
        private readonly ITenantContextProvider _tenantProvider;
        private readonly IRetentionService _retentionService;
        private readonly IBiAnalyticsService _biService;

        public ReportsService(
            ITenantContextProvider tenantProvider,
            IRetentionService retentionService,
            IBiAnalyticsService biService)
        {
            _tenantProvider = tenantProvider;
            _retentionService = retentionService;
            _biService = biService;
        }

        public async Task<ReportFilterOptionsDto> GetFilterOptionsAsync()
        {
            using var db = _tenantProvider.CreateActiveDbContext();

            var customerNames = await db.Customers.AsNoTracking()
                .OrderBy(c => c.FirstName).ThenBy(c => c.LastName)
                .Select(c => (c.FirstName + " " + (c.MiddleName ?? "") + " " + c.LastName).Replace("  ", " ").Trim())
                .Distinct()
                .ToListAsync();

            var promoNames = await db.Promotions.AsNoTracking()
                .Select(p => p.PromoName)
                .ToListAsync();

            var rewardNames = await db.LoyaltyRewards.AsNoTracking()
                .Select(r => r.RewardName)
                .ToListAsync();

            var auditRecords = await _retentionService.GetRewardAuditAsync();

            var allRewards = promoNames
                .Concat(rewardNames)
                .Concat(auditRecords.Select(a => a.RewardName))
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();

            var issuers = auditRecords
                .Select(a => a.IssuedBy)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();

            return new ReportFilterOptionsDto
            {
                Customers = customerNames.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s).ToList(),
                RewardsAndPromotions = allRewards,
                IssuedByUsers = issuers,
                ActivityTypes = new List<string> { "Purchase", "Reward Issued", "Reward Redeemed", "Support Ticket" },
                Statuses = new List<string> { "Active", "Inactive", "Scheduled", "Expired", "Issued", "Redeemed", "Converted", "Completed", "Pending", "Resolved", "High-Value", "Regular", "New" }
            };
        }

        public async Task<GeneratedReportDto> GenerateReportAsync(
            string reportType,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? customer = null,
            string? reward = null,
            string? activityType = null,
            string? status = null,
            string? issuedBy = null)
        {
            var start = (fromDate ?? DateTime.UtcNow.Date.AddMonths(-3)).Date;
            var end = (toDate ?? DateTime.UtcNow.Date).Date;
            var endInclusive = end.AddDays(1).AddTicks(-1);
            string tenant = _tenantProvider.CurrentTenant;

            var report = new GeneratedReportDto
            {
                ReportType = string.IsNullOrWhiteSpace(reportType) ? "Customer Loyalty & Retention Report" : reportType,
                TenantCode = tenant,
                FromDate = start,
                ToDate = end
            };

            switch (report.ReportType)
            {
                case "Rewards & Promotions Issuance Report":
                    await BuildRewardIssuanceReportAsync(report, start, end, customer, reward, status, issuedBy);
                    break;

                case "Promotions & Loyalty Campaigns Report":
                    await BuildPromotionsCampaignReportAsync(report, start, end, reward, status);
                    break;

                case "Customer Activity Report":
                    await BuildCustomerActivityReportAsync(report, start, endInclusive, customer, reward, activityType, status, issuedBy);
                    break;

                case "Purchase and Sales Report":
                    await BuildPurchaseSalesReportAsync(report, start, endInclusive, customer, status);
                    break;

                case "Customer Support & Resolution Report":
                    await BuildSupportReportAsync(report, start, endInclusive, customer, status);
                    break;

                default:
                    await BuildLoyaltyRetentionReportAsync(report, start, endInclusive, customer, reward, status, issuedBy);
                    break;
            }

            report.SummaryText = report.HeadlineSummary;
            return report;
        }

        public async Task<ReportDetailDto> GetReportRecordDetailsAsync(
            string reportType,
            string recordKey,
            DateTime? fromDate = null,
            DateTime? toDate = null)
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            var start = (fromDate ?? DateTime.UtcNow.Date.AddMonths(-3)).Date;
            var end = (toDate ?? DateTime.UtcNow.Date).Date;

            if (recordKey.StartsWith("CUST:", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(recordKey[5..], out int customerId))
            {
                var cust = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId);
                var purchases = await db.Purchases.AsNoTracking()
                    .Where(p => p.CustomerId == customerId && !p.IsArchived)
                    .Include(p => p.PurchaseItems).ThenInclude(i => i.Product)
                    .OrderByDescending(p => p.PurchaseDate)
                    .ToListAsync();
                var audits = (await _retentionService.GetRewardAuditAsync())
                    .Where(a => a.CustomerId == customerId || (cust != null && a.CustomerName.Equals(cust.FullName, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                var detail = new ReportDetailDto
                {
                    Title = $"Customer Profile — {cust?.FullName ?? $"Customer #{customerId}"}",
                    Subtitle = $"Complete purchase and reward issuance history ({start:MMM dd, yyyy} – {end:MMM dd, yyyy})",
                    DetailTableTitle = "Rewards & Promotions Received",
                    Columns = new List<string> { "Date & Time", "Reward / Promotion", "Type", "Reason", "Issued By", "Status" }
                };

                detail.SummaryFields["Customer Name"] = cust?.FullName ?? $"Customer #{customerId}";
                detail.SummaryFields["Email"] = cust?.EmailAddress ?? "—";
                detail.SummaryFields["Loyalty Points"] = (cust?.LoyaltyPoints ?? 0).ToString("N0");
                detail.SummaryFields["Total Purchases"] = purchases.Count.ToString("N0");
                detail.SummaryFields["Total Spend"] = $"₱{purchases.Sum(p => p.TotalAmount):N2}";
                detail.SummaryFields["Rewards Received"] = audits.Count.ToString("N0");

                foreach (var a in audits)
                {
                    detail.Rows.Add(new Dictionary<string, string>
                    {
                        ["Date & Time"] = a.IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                        ["Reward / Promotion"] = a.RewardName,
                        ["Type"] = a.RewardType,
                        ["Reason"] = a.Reason,
                        ["Issued By"] = a.IssuedBy,
                        ["Status"] = a.Status
                    });
                }

                return detail;
            }

            if (recordKey.StartsWith("PUR:", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(recordKey[4..], out int purchaseId))
            {
                var purchase = await db.Purchases.AsNoTracking()
                    .Include(p => p.Customer)
                    .Include(p => p.PurchaseItems).ThenInclude(i => i.Product)
                    .Include(p => p.Payments)
                    .FirstOrDefaultAsync(p => p.PurchaseId == purchaseId);

                var payment = purchase?.Payments.OrderByDescending(x => x.PaymentId).FirstOrDefault();

                var detail = new ReportDetailDto
                {
                    Title = $"Purchase Order #{purchaseId}",
                    Subtitle = $"Order recorded on {purchase?.PurchaseDate.ToLocalTime():MMM dd, yyyy hh:mm tt}",
                    DetailTableTitle = "Purchased Line Items",
                    Columns = new List<string> { "Product Name", "Quantity", "Unit Price", "Subtotal" }
                };

                detail.SummaryFields["Order ID"] = $"#{purchaseId}";
                detail.SummaryFields["Customer"] = purchase?.Customer?.FullName ?? "Walk-in";
                detail.SummaryFields["Payment Method"] = payment?.PaymentMethod ?? "Cash";
                detail.SummaryFields["Payment Status"] = payment?.Status ?? "Completed";
                detail.SummaryFields["Total Amount"] = $"₱{(purchase?.TotalAmount ?? 0m):N2}";
                detail.SummaryFields["Order Date"] = purchase?.PurchaseDate.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt") ?? "—";

                if (purchase != null)
                {
                    foreach (var item in purchase.PurchaseItems)
                    {
                        detail.Rows.Add(new Dictionary<string, string>
                        {
                            ["Product Name"] = item.Product?.ProductName ?? $"Product #{item.ProductId}",
                            ["Quantity"] = item.Quantity.ToString("N0"),
                            ["Unit Price"] = $"₱{item.UnitPrice:N2}",
                            ["Subtotal"] = $"₱{item.SubTotal:N2}"
                        });
                    }
                }

                return detail;
            }

            if (recordKey.StartsWith("PROMO:", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(recordKey[6..], out int promoId))
            {
                var promo = (await _retentionService.GetSegmentPromotionsAsync()).FirstOrDefault(p => p.PromotionId == promoId);
                var audits = (await _retentionService.GetRewardAuditAsync())
                    .Where(a => a.RewardId == promoId && a.RewardType.Equals("Promotion", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var detail = new ReportDetailDto
                {
                    Title = $"Promotion Campaign — {promo?.PromoName ?? $"Promotion #{promoId}"}",
                    Subtitle = promo != null ? $"{promo.StartDate:MMM dd, yyyy} – {promo.EndDate:MMM dd, yyyy}" : string.Empty,
                    DetailTableTitle = "Issued Recipients & Audit Reasons",
                    Columns = new List<string> { "Customer Name", "Reason", "Date & Time", "Issued By", "Status" }
                };

                detail.SummaryFields["Promotion Name"] = promo?.PromoName ?? $"Promotion #{promoId}";
                detail.SummaryFields["Offer"] = promo?.DiscountDisplay ?? "—";
                detail.SummaryFields["Target Segment"] = promo?.TargetSegment ?? "All";
                detail.SummaryFields["Status"] = promo?.ComputedStatus ?? "—";
                detail.SummaryFields["Total Issued"] = (promo?.TargetedCustomerCount ?? audits.Count).ToString("N0");
                detail.SummaryFields["Conversion Rate"] = $"{(promo?.ConversionRatePercent ?? 0m):N1}%";

                foreach (var a in audits)
                {
                    detail.Rows.Add(new Dictionary<string, string>
                    {
                        ["Customer Name"] = a.CustomerName,
                        ["Reason"] = a.Reason,
                        ["Date & Time"] = a.IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                        ["Issued By"] = a.IssuedBy,
                        ["Status"] = a.Status
                    });
                }

                return detail;
            }

            if (recordKey.StartsWith("REW:", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(recordKey[4..], out int rewardId))
            {
                var reward = await db.LoyaltyRewards.AsNoTracking().FirstOrDefaultAsync(r => r.LoyaltyRewardId == rewardId);
                var audits = (await _retentionService.GetRewardAuditAsync())
                    .Where(a => a.RewardId == rewardId && !a.RewardType.Equals("Promotion", StringComparison.OrdinalIgnoreCase))
                    .ToList();

                var detail = new ReportDetailDto
                {
                    Title = $"Loyalty Reward — {reward?.RewardName ?? $"Reward #{rewardId}"}",
                    Subtitle = "Issuance and redemption history for this loyalty reward",
                    DetailTableTitle = "Reward Issuance Audit Log",
                    Columns = new List<string> { "Customer Name", "Reason", "Date & Time", "Issued By", "Status" }
                };

                detail.SummaryFields["Reward Name"] = reward?.RewardName ?? $"Reward #{rewardId}";
                detail.SummaryFields["Reward Value"] = reward?.RewardValueDisplay ?? "—";
                detail.SummaryFields["Points Required"] = (reward?.PointsRequired ?? 0).ToString("N0");
                detail.SummaryFields["Status"] = (reward?.IsActive ?? false) ? "Active" : "Inactive";
                detail.SummaryFields["Times Issued"] = audits.Count.ToString("N0");

                foreach (var a in audits)
                {
                    detail.Rows.Add(new Dictionary<string, string>
                    {
                        ["Customer Name"] = a.CustomerName,
                        ["Reason"] = a.Reason,
                        ["Date & Time"] = a.IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                        ["Issued By"] = a.IssuedBy,
                        ["Status"] = a.Status
                    });
                }

                return detail;
            }

            if (recordKey.StartsWith("SUP:", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(recordKey[4..], out int ticketId))
            {
                var dash = await _biService.GetComprehensiveDashboardAsync();
                var ticket = dash.SupportRecords.FirstOrDefault(t => t.CustomerSupportId == ticketId);

                var detail = new ReportDetailDto
                {
                    Title = $"Support Ticket #{ticketId}",
                    Subtitle = ticket != null ? $"Submitted {ticket.CreatedAt.ToLocalTime():MMM dd, yyyy hh:mm tt}" : string.Empty,
                    DetailTableTitle = "Ticket Message",
                    Columns = new List<string> { "Field", "Details" }
                };

                detail.SummaryFields["Ticket ID"] = $"#{ticketId}";
                detail.SummaryFields["Customer"] = ticket?.CustomerName ?? "Unknown";
                detail.SummaryFields["Category"] = ticket?.Type ?? "General";
                detail.SummaryFields["Status"] = ticket?.Status ?? "Pending";

                if (ticket != null)
                {
                    detail.Rows.Add(new Dictionary<string, string>
                    {
                        ["Field"] = "Customer Message",
                        ["Details"] = ticket.Message
                    });
                }

                return detail;
            }

            if (recordKey.StartsWith("AUD:", StringComparison.OrdinalIgnoreCase))
            {
                string keyBody = recordKey[4..];
                var allAudits = await _retentionService.GetRewardAuditAsync();
                RewardAuditRecordDto? match = null;

                if (int.TryParse(keyBody, out int auditId) && auditId > 0)
                    match = allAudits.FirstOrDefault(a => a.AuditLogId == auditId);

                match ??= allAudits.FirstOrDefault(a => $"{a.CustomerId}_{a.RewardId}_{a.IssuedAt.Ticks}" == keyBody);

                var detail = new ReportDetailDto
                {
                    Title = $"Reward Issuance Record — {match?.RewardName ?? "Reward"}",
                    Subtitle = "Permanent read-only reward issuance audit details",
                    DetailTableTitle = "Customer Reward History",
                    Columns = new List<string> { "Date & Time", "Reward / Promotion", "Reason", "Issued By", "Status" }
                };

                if (match != null)
                {
                    detail.SummaryFields["Customer Name"] = match.CustomerName;
                    detail.SummaryFields["Reward Name"] = match.RewardName;
                    detail.SummaryFields["Type"] = match.RewardType;
                    detail.SummaryFields["Reason"] = match.Reason;
                    detail.SummaryFields["Issued By"] = $"{match.IssuedBy} ({match.ActorRole})";
                    detail.SummaryFields["Date & Time"] = match.IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt");

                    foreach (var a in allAudits.Where(x => x.CustomerName.Equals(match.CustomerName, StringComparison.OrdinalIgnoreCase)))
                    {
                        detail.Rows.Add(new Dictionary<string, string>
                        {
                            ["Date & Time"] = a.IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                            ["Reward / Promotion"] = a.RewardName,
                            ["Reason"] = a.Reason,
                            ["Issued By"] = a.IssuedBy,
                            ["Status"] = a.Status
                        });
                    }
                }

                return detail;
            }

            return new ReportDetailDto
            {
                Title = $"{reportType} — Record Details",
                Subtitle = "No detailed breakdown found for the selected record."
            };
        }

        private async Task BuildLoyaltyRetentionReportAsync(
            GeneratedReportDto report,
            DateTime start,
            DateTime endInclusive,
            string? customer,
            string? reward,
            string? status,
            string? issuedBy)
        {
            var customers = await _retentionService.GetRetentionCustomersAsync();
            var audits = await _retentionService.GetRewardAuditAsync(fromDate: start, toDate: endInclusive.Date, reward: reward, issuedBy: issuedBy);

            var auditsByCust = audits
                .GroupBy(a => a.CustomerId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.IssuedAt).ToList());

            IEnumerable<RetentionCustomerDto> filtered = customers;

            if (!string.IsNullOrWhiteSpace(customer))
                filtered = filtered.Where(c => c.FullName.Contains(customer.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(c => c.SegmentTag.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(reward) || !string.IsNullOrWhiteSpace(issuedBy))
                filtered = filtered.Where(c => auditsByCust.ContainsKey(c.CustomerId));

            var rows = filtered.OrderByDescending(c => c.LoyaltyPoints).ThenByDescending(c => c.TotalSpent).ToList();

            int vipCount = rows.Count(c => c.IsLoyalVip);
            int inactiveCount = rows.Count(c => c.IsInactive);
            int totalPoints = rows.Sum(c => c.LoyaltyPoints);

            report.Kpis = new List<ReportKpiDto>
            {
                new() { Title = "Matching Customers", Value = rows.Count.ToString("N0") },
                new() { Title = "Loyal VIP Members", Value = vipCount.ToString("N0") },
                new() { Title = "Inactive At-Risk", Value = inactiveCount.ToString("N0") },
                new() { Title = "Total Loyalty Points", Value = totalPoints.ToString("N0") }
            };

            report.HeadlineSummary = $"{report.ReportType} ({report.TenantCode}) | {start:MMM dd, yyyy} – {endInclusive:MMM dd, yyyy} | {rows.Count:N0} customer(s) | {vipCount:N0} VIPs | {inactiveCount:N0} Inactive";
            report.Columns = new List<string> { "Customer Name", "Segment", "Loyalty Points", "Visits", "Total Spent", "Rewards Received", "Last Reward / Reason", "Last Purchase" };

            foreach (var c in rows)
            {
                auditsByCust.TryGetValue(c.CustomerId, out var custAudits);
                var latest = custAudits?.FirstOrDefault();
                string lastRewardSummary = latest != null
                    ? $"{latest.RewardName} ({latest.Reason})"
                    : "None in period";

                report.Rows.Add(new Dictionary<string, string>
                {
                    ["Customer Name"] = c.FullName,
                    ["Segment"] = c.SegmentTag,
                    ["Loyalty Points"] = c.LoyaltyPoints.ToString("N0"),
                    ["Visits"] = c.VisitCount.ToString("N0"),
                    ["Total Spent"] = $"₱{c.TotalSpent:N2}",
                    ["Rewards Received"] = (custAudits?.Count ?? c.RewardsReceivedCount).ToString("N0"),
                    ["Last Reward / Reason"] = lastRewardSummary,
                    ["Last Purchase"] = c.LastPurchaseDate.HasValue ? c.LastPurchaseDate.Value.ToLocalTime().ToString("yyyy-MM-dd") : "No purchases"
                });
                report.RowKeys.Add($"CUST:{c.CustomerId}");
            }
        }

        private async Task BuildRewardIssuanceReportAsync(
            GeneratedReportDto report,
            DateTime start,
            DateTime end,
            string? customer,
            string? reward,
            string? status,
            string? issuedBy)
        {
            var audits = await _retentionService.GetRewardAuditAsync(
                fromDate: start,
                toDate: end,
                reward: reward,
                issuedBy: issuedBy);

            IEnumerable<RewardAuditRecordDto> filtered = audits;

            if (!string.IsNullOrWhiteSpace(customer))
                filtered = filtered.Where(a => a.CustomerName.Contains(customer.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(a => a.Status.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));

            var rows = filtered.OrderByDescending(a => a.IssuedAt).ToList();
            int uniqueCustomers = rows.Select(r => r.CustomerName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            int uniqueRewards = rows.Select(r => r.RewardName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            string topIssuer = rows.GroupBy(r => r.IssuedBy).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "—";

            report.Kpis = new List<ReportKpiDto>
            {
                new() { Title = "Rewards Issued", Value = rows.Count.ToString("N0") },
                new() { Title = "Unique Recipients", Value = uniqueCustomers.ToString("N0") },
                new() { Title = "Distinct Rewards", Value = uniqueRewards.ToString("N0") },
                new() { Title = "Top Issuer", Value = topIssuer }
            };

            report.HeadlineSummary = $"{report.ReportType} ({report.TenantCode}) | {start:MMM dd, yyyy} – {end:MMM dd, yyyy} | {rows.Count:N0} issuance record(s)";
            report.Columns = new List<string> { "Customer Name", "Reward / Promotion", "Type", "Issuance Reason", "Date and Time", "Issued By", "Status" };

            foreach (var a in rows)
            {
                report.Rows.Add(new Dictionary<string, string>
                {
                    ["Customer Name"] = a.CustomerName,
                    ["Reward / Promotion"] = a.RewardName,
                    ["Type"] = a.RewardType,
                    ["Issuance Reason"] = a.Reason,
                    ["Date and Time"] = a.IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                    ["Issued By"] = a.IssuedBy,
                    ["Status"] = a.Status
                });

                string key = a.AuditLogId > 0
                    ? $"AUD:{a.AuditLogId}"
                    : $"AUD:{a.CustomerId}_{a.RewardId}_{a.IssuedAt.Ticks}";
                report.RowKeys.Add(key);
            }
        }

        private async Task BuildPromotionsCampaignReportAsync(
            GeneratedReportDto report,
            DateTime start,
            DateTime end,
            string? reward,
            string? status)
        {
            var catalog = await _retentionService.GetRetentionCatalogAsync();

            IEnumerable<RetentionCatalogItemDto> filtered = catalog;

            if (!string.IsNullOrWhiteSpace(reward))
                filtered = filtered.Where(x => x.Name.Contains(reward.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(x => x.ComputedStatus.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));

            var rows = filtered.ToList();
            int activeCount = rows.Count(x => x.ComputedStatus.Equals("Active", StringComparison.OrdinalIgnoreCase));
            int totalIssued = rows.Sum(x => x.IssuedCount);
            decimal avgConv = rows.Count > 0 ? Math.Round(rows.Average(x => x.ConversionRatePercent), 1) : 0m;

            report.Kpis = new List<ReportKpiDto>
            {
                new() { Title = "Total Offers", Value = rows.Count.ToString("N0") },
                new() { Title = "Active & Usable", Value = activeCount.ToString("N0") },
                new() { Title = "Total Issued", Value = totalIssued.ToString("N0") },
                new() { Title = "Avg Conversion", Value = $"{avgConv:N1}%" }
            };

            report.HeadlineSummary = $"{report.ReportType} ({report.TenantCode}) | {rows.Count:N0} offer(s) | {activeCount:N0} Active | {totalIssued:N0} total issuances";
            report.Columns = new List<string> { "Type", "Reward / Promotion Name", "Offer / Value", "Target Segment", "Validity", "Status", "Issued", "Conversion" };

            foreach (var item in rows)
            {
                string validity = item.SourceType == "Promotion" && item.StartDate.HasValue && item.EndDate.HasValue
                    ? $"{item.StartDate.Value:MMM dd, yyyy} – {item.EndDate.Value:MMM dd, yyyy}"
                    : "Ongoing";

                report.Rows.Add(new Dictionary<string, string>
                {
                    ["Type"] = item.SourceType == "LoyaltyReward" ? "Loyalty Reward" : "Promotion",
                    ["Reward / Promotion Name"] = item.Name,
                    ["Offer / Value"] = item.OfferDisplay,
                    ["Target Segment"] = item.TargetSegment,
                    ["Validity"] = validity,
                    ["Status"] = item.ComputedStatus,
                    ["Issued"] = item.IssuedCount.ToString("N0"),
                    ["Conversion"] = $"{item.ConversionRatePercent:N1}%"
                });

                report.RowKeys.Add(item.SourceType == "LoyaltyReward" ? $"REW:{item.ItemId}" : $"PROMO:{item.ItemId}");
            }
        }

        private async Task BuildCustomerActivityReportAsync(
            GeneratedReportDto report,
            DateTime start,
            DateTime endInclusive,
            string? customer,
            string? reward,
            string? activityType,
            string? status,
            string? issuedBy)
        {
            using var db = _tenantProvider.CreateActiveDbContext();

            var timeline = new List<(DateTime OccurredAt, string CustomerName, string Activity, string Details, string Actor, string Status, string Key, string RewardRef)>();

            var purchases = await db.Purchases.AsNoTracking()
                .Where(p => !p.IsArchived && p.PurchaseDate >= start && p.PurchaseDate <= endInclusive)
                .Include(p => p.Customer)
                .Include(p => p.PurchaseItems).ThenInclude(i => i.Product)
                .Include(p => p.Payments)
                .ToListAsync();

            foreach (var p in purchases)
            {
                var pay = p.Payments.OrderByDescending(x => x.PaymentId).FirstOrDefault();
                string items = p.PurchaseItems.Count > 0
                    ? string.Join(", ", p.PurchaseItems.Select(i => $"{i.Quantity}x {i.Product?.ProductName ?? $"Item #{i.ProductId}"}"))
                    : "Coffee Shop Order";

                timeline.Add((
                    p.PurchaseDate,
                    p.Customer?.FullName ?? "Walk-in",
                    "Purchase",
                    $"{items} — ₱{p.TotalAmount:N2}",
                    pay?.RecordedBy ?? "Staff",
                    pay?.Status ?? "Completed",
                    $"PUR:{p.PurchaseId}",
                    string.Empty));
            }

            var audits = await _retentionService.GetRewardAuditAsync(fromDate: start, toDate: endInclusive.Date);
            foreach (var a in audits)
            {
                string actType = a.Status.Equals("Redeemed", StringComparison.OrdinalIgnoreCase) ? "Reward Redeemed" : "Reward Issued";
                string key = a.AuditLogId > 0 ? $"AUD:{a.AuditLogId}" : $"AUD:{a.CustomerId}_{a.RewardId}_{a.IssuedAt.Ticks}";
                timeline.Add((
                    a.IssuedAt,
                    a.CustomerName,
                    actType,
                    $"{a.RewardName} — Reason: {a.Reason}",
                    a.IssuedBy,
                    a.Status,
                    key,
                    a.RewardName));
            }

            var dash = await _biService.GetComprehensiveDashboardAsync(start, endInclusive.Date);
            foreach (var t in dash.SupportRecords.Where(x => x.CreatedAt >= start && x.CreatedAt <= endInclusive))
            {
                timeline.Add((
                    t.CreatedAt,
                    t.CustomerName,
                    "Support Ticket",
                    $"[{t.Type}] {t.Message}",
                    "Customer",
                    t.Status,
                    $"SUP:{t.CustomerSupportId}",
                    string.Empty));
            }

            IEnumerable<(DateTime OccurredAt, string CustomerName, string Activity, string Details, string Actor, string Status, string Key, string RewardRef)> filtered = timeline;

            if (!string.IsNullOrWhiteSpace(customer))
                filtered = filtered.Where(x => x.CustomerName.Contains(customer.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(reward))
                filtered = filtered.Where(x => x.RewardRef.Contains(reward.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(activityType))
                filtered = filtered.Where(x => x.Activity.Equals(activityType.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(x => x.Status.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(issuedBy))
                filtered = filtered.Where(x => x.Actor.Equals(issuedBy.Trim(), StringComparison.OrdinalIgnoreCase));

            var rows = filtered.OrderByDescending(x => x.OccurredAt).ToList();

            report.Kpis = new List<ReportKpiDto>
            {
                new() { Title = "Total Activities", Value = rows.Count.ToString("N0") },
                new() { Title = "Purchases", Value = rows.Count(x => x.Activity == "Purchase").ToString("N0") },
                new() { Title = "Rewards Activity", Value = rows.Count(x => x.Activity.StartsWith("Reward")).ToString("N0") },
                new() { Title = "Support Tickets", Value = rows.Count(x => x.Activity == "Support Ticket").ToString("N0") }
            };

            report.HeadlineSummary = $"{report.ReportType} ({report.TenantCode}) | {start:MMM dd, yyyy} – {endInclusive:MMM dd, yyyy} | {rows.Count:N0} activity event(s)";
            report.Columns = new List<string> { "Date and Time", "Customer Name", "Activity Type", "Details / Reason", "Recorded / Issued By", "Status" };

            foreach (var r in rows)
            {
                report.Rows.Add(new Dictionary<string, string>
                {
                    ["Date and Time"] = r.OccurredAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                    ["Customer Name"] = r.CustomerName,
                    ["Activity Type"] = r.Activity,
                    ["Details / Reason"] = r.Details,
                    ["Recorded / Issued By"] = r.Actor,
                    ["Status"] = r.Status
                });
                report.RowKeys.Add(r.Key);
            }
        }

        private async Task BuildPurchaseSalesReportAsync(
            GeneratedReportDto report,
            DateTime start,
            DateTime endInclusive,
            string? customer,
            string? status)
        {
            using var db = _tenantProvider.CreateActiveDbContext();

            var purchases = await db.Purchases.AsNoTracking()
                .Where(p => !p.IsArchived && p.PurchaseDate >= start && p.PurchaseDate <= endInclusive)
                .Include(p => p.Customer)
                .Include(p => p.PurchaseItems).ThenInclude(i => i.Product)
                .Include(p => p.Payments)
                .OrderByDescending(p => p.PurchaseDate)
                .ToListAsync();

            var projected = purchases.Select(p =>
            {
                var pay = p.Payments.OrderByDescending(x => x.PaymentId).FirstOrDefault();
                string custName = p.Customer?.FullName ?? "Walk-in";
                string items = p.PurchaseItems.Count > 0
                    ? string.Join(", ", p.PurchaseItems.Select(i => $"{i.Quantity}x {i.Product?.ProductName ?? $"Product #{i.ProductId}"}"))
                    : "Order Items";
                int qty = p.PurchaseItems.Count > 0 ? p.PurchaseItems.Sum(i => i.Quantity) : 1;
                return new
                {
                    p.PurchaseId,
                    p.PurchaseDate,
                    CustomerName = custName,
                    ItemsSummary = items,
                    Quantity = qty,
                    PaymentMethod = pay?.PaymentMethod ?? "Cash",
                    PaymentStatus = pay?.Status ?? "Completed",
                    p.TotalAmount
                };
            }).AsEnumerable();

            if (!string.IsNullOrWhiteSpace(customer))
                projected = projected.Where(p => p.CustomerName.Contains(customer.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(status))
                projected = projected.Where(p => p.PaymentStatus.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));

            var rows = projected.ToList();
            decimal grossSales = rows.Sum(r => r.TotalAmount);
            decimal avgTicket = rows.Count > 0 ? grossSales / rows.Count : 0m;
            int totalQty = rows.Sum(r => r.Quantity);

            report.Kpis = new List<ReportKpiDto>
            {
                new() { Title = "Total Orders", Value = rows.Count.ToString("N0") },
                new() { Title = "Gross Sales", Value = $"₱{grossSales:N2}" },
                new() { Title = "Avg Order Value", Value = $"₱{avgTicket:N2}" },
                new() { Title = "Items Sold", Value = totalQty.ToString("N0") }
            };

            report.HeadlineSummary = $"{report.ReportType} ({report.TenantCode}) | {start:MMM dd, yyyy} – {endInclusive:MMM dd, yyyy} | {rows.Count:N0} order(s) | Gross Sales: ₱{grossSales:N2}";
            report.Columns = new List<string> { "Order ID", "Date and Time", "Customer Name", "Items Purchased", "Qty", "Payment Method", "Status", "Total Amount" };

            foreach (var p in rows)
            {
                report.Rows.Add(new Dictionary<string, string>
                {
                    ["Order ID"] = $"#{p.PurchaseId}",
                    ["Date and Time"] = p.PurchaseDate.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                    ["Customer Name"] = p.CustomerName,
                    ["Items Purchased"] = p.ItemsSummary,
                    ["Qty"] = p.Quantity.ToString("N0"),
                    ["Payment Method"] = p.PaymentMethod,
                    ["Status"] = p.PaymentStatus,
                    ["Total Amount"] = $"₱{p.TotalAmount:N2}"
                });
                report.RowKeys.Add($"PUR:{p.PurchaseId}");
            }
        }

        private async Task BuildSupportReportAsync(
            GeneratedReportDto report,
            DateTime start,
            DateTime endInclusive,
            string? customer,
            string? status)
        {
            var dash = await _biService.GetComprehensiveDashboardAsync(start, endInclusive.Date);
            IEnumerable<BiSupportRecordDto> filtered = dash.SupportRecords
                .Where(t => t.CreatedAt >= start && t.CreatedAt <= endInclusive);

            if (!string.IsNullOrWhiteSpace(customer))
                filtered = filtered.Where(t => t.CustomerName.Contains(customer.Trim(), StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrWhiteSpace(status))
                filtered = filtered.Where(t => t.Status.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));

            var rows = filtered.OrderByDescending(t => t.CreatedAt).ToList();
            int resolved = rows.Count(t => t.Status.Equals("Resolved", StringComparison.OrdinalIgnoreCase));
            int pending = rows.Count - resolved;
            decimal rate = rows.Count > 0 ? Math.Round((decimal)resolved / rows.Count * 100m, 1) : 0m;

            report.Kpis = new List<ReportKpiDto>
            {
                new() { Title = "Total Tickets", Value = rows.Count.ToString("N0") },
                new() { Title = "Open / Pending", Value = pending.ToString("N0") },
                new() { Title = "Resolved", Value = resolved.ToString("N0") },
                new() { Title = "Resolution Rate", Value = $"{rate:N1}%" }
            };

            report.HeadlineSummary = $"{report.ReportType} ({report.TenantCode}) | {start:MMM dd, yyyy} – {endInclusive:MMM dd, yyyy} | {rows.Count:N0} ticket(s) | {resolved:N0} Resolved ({rate:N1}%)";
            report.Columns = new List<string> { "Ticket ID", "Date and Time", "Customer Name", "Category", "Status", "Message" };

            foreach (var t in rows)
            {
                report.Rows.Add(new Dictionary<string, string>
                {
                    ["Ticket ID"] = $"#{t.CustomerSupportId}",
                    ["Date and Time"] = t.CreatedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt"),
                    ["Customer Name"] = t.CustomerName,
                    ["Category"] = t.Type,
                    ["Status"] = t.Status,
                    ["Message"] = t.Message
                });
                report.RowKeys.Add($"SUP:{t.CustomerSupportId}");
            }
        }
    }
}