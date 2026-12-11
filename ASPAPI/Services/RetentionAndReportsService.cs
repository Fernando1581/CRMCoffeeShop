using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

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
        Task<List<BiCustomerDetailDto>> GetInactiveCustomersAsync();
        Task<SegmentPromotionDto> CreateReengagementCampaignAsync(SegmentPromotionRequest request);
    }

    public class RetentionService : IRetentionService
    {
        private readonly ITenantContextProvider _tenantProvider;
        private readonly IBiAnalyticsService _biService;

        public RetentionService(ITenantContextProvider tenantProvider, IBiAnalyticsService biService)
        {
            _tenantProvider = tenantProvider;
            _biService = biService;
        }

        public async Task<List<LoyaltyReward>> GetRewardsAsync()
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            return await db.LoyaltyRewards.AsNoTracking()
                .OrderBy(r => r.PointsRequired)
                .ToListAsync();
        }

        public async Task<LoyaltyReward> SaveRewardAsync(LoyaltyRewardRequest request, int? id = null)
        {
            if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only Managers or Admins can manage loyalty rewards.");

            using var db = _tenantProvider.CreateActiveDbContext();
            LoyaltyReward reward;
            bool isUpdate = id is > 0;

            if (isUpdate)
            {
                reward = await db.LoyaltyRewards.FindAsync(id!.Value)
                         ?? throw new InvalidOperationException("Loyalty reward not found.");
                reward.RewardName = request.RewardName.Trim();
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
                    RewardName = request.RewardName.Trim(),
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
                EntityName = reward.RewardName,
                Action = isUpdate ? "Updated" : "Created",
                Reason = $"{(isUpdate ? "Updated" : "Created")} loyalty reward ({reward.PointsRequired} pts -> {reward.RewardValueDisplay})",
                PerformedBy = _tenantProvider.CurrentActor,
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
            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "LoyaltyReward",
                EntityId = reward.LoyaltyRewardId,
                EntityName = $"{reward.RewardName} -> {customer.FullName}",
                Action = "Redeemed",
                Reason = $"Redeemed {reward.PointsRequired} pts (Remaining balance: {customer.LoyaltyPoints} pts)",
                PerformedBy = _tenantProvider.CurrentActor,
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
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
                .OrderByDescending(p => p.StartDate)
                .ToListAsync();

            var purchases = await db.Purchases.AsNoTracking()
                .Where(p => !p.IsArchived)
                .ToListAsync();

            var now = DateTime.UtcNow.Date;
            var result = new List<SegmentPromotionDto>();

            foreach (var p in promos)
            {
                string status = !p.IsActive
                    ? "Expired"
                    : now < p.StartDate.Date
                        ? "Scheduled"
                        : now > p.EndDate.Date
                            ? "Expired"
                            : "Active";

                var participants = new List<PromotionParticipantDto>();
                int converted = 0;

                foreach (var a in p.Assignments)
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
                    DiscountDisplay = p.DiscountDisplay,
                    DiscountPercent = p.DiscountPercent,
                    TargetSegment = string.IsNullOrWhiteSpace(p.TargetSegment) ? "All" : p.TargetSegment,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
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

            var dashboard = await _biService.GetComprehensiveDashboardAsync();
            var targetCustomerIds = new HashSet<int>();

            if (request.SpecificCustomerIds is { Count: > 0 })
            {
                foreach (var id in request.SpecificCustomerIds.Distinct())
                    targetCustomerIds.Add(id);
            }
            else
            {
                var matching = request.TargetSegment.Equals("All", StringComparison.OrdinalIgnoreCase)
                    ? dashboard.AllCustomerDetails
                    : dashboard.AllCustomerDetails
                        .Where(c => c.Segment.Equals(request.TargetSegment, StringComparison.OrdinalIgnoreCase))
                        .ToList();

                foreach (var c in matching)
                    targetCustomerIds.Add(c.CustomerId);
            }

            using var db = _tenantProvider.CreateActiveDbContext();
            var validCustomerIds = await db.Customers
                .Where(c => !c.IsArchived && targetCustomerIds.Contains(c.CustomerId))
                .Select(c => c.CustomerId)
                .ToListAsync();

            var promo = new Promotion
            {
                PromoName = request.PromoName.Trim(),
                Description = request.Description.Trim(),
                DiscountDisplay = request.DiscountDisplay.Trim(),
                DiscountPercent = request.DiscountPercent,
                TargetSegment = string.IsNullOrWhiteSpace(request.TargetSegment) ? "All" : request.TargetSegment.Trim(),
                StartDate = request.StartDate.Date,
                EndDate = request.EndDate.Date,
                IsActive = request.IsActive,
                UpdatedAt = DateTime.UtcNow,
                IsSynced = false
            };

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

            db.Promotions.Add(promo);
            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "Promotion",
                EntityId = 0,
                EntityName = promo.PromoName,
                Action = "Created",
                Reason = $"Created promotion for segment '{promo.TargetSegment}' targeting {validCustomerIds.Count} customer(s)",
                PerformedBy = _tenantProvider.CurrentActor,
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });

            await db.SaveChangesAsync();
            return (await GetSegmentPromotionsAsync()).First(x => x.PromotionId == promo.PromotionId);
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
    }

    public interface IReportsService
    {
        Task<GeneratedReportDto> GenerateReportAsync(string reportType, DateTime? fromDate = null, DateTime? toDate = null);
    }

    public class ReportsService : IReportsService
    {
        private readonly ITenantContextProvider _tenantProvider;
        private readonly IBiAnalyticsService _biService;
        private readonly IRetentionService _retentionService;

        public ReportsService(
            ITenantContextProvider tenantProvider,
            IBiAnalyticsService biService,
            IRetentionService retentionService)
        {
            _tenantProvider = tenantProvider;
            _biService = biService;
            _retentionService = retentionService;
        }

        public async Task<GeneratedReportDto> GenerateReportAsync(string reportType, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var end = (toDate ?? DateTime.UtcNow).Date.AddDays(1).AddTicks(-1);
            var start = (fromDate ?? DateTime.UtcNow.AddMonths(-3)).Date;
            var tenant = _tenantProvider.CurrentTenant;
            using var db = _tenantProvider.CreateActiveDbContext();
            var dash = await _biService.GetComprehensiveDashboardAsync(start, end);

            var dto = new GeneratedReportDto
            {
                ReportType = reportType,
                TenantCode = tenant,
                FromDate = start,
                ToDate = end
            };

            if (reportType.Contains("Activity", StringComparison.OrdinalIgnoreCase))
            {
                dto.Columns = new List<string> { "Customer ID", "Customer Name", "Email", "Segment", "Purchases", "Total Spent", "Loyalty Pts", "Last Purchase" };
                dto.Rows = dash.AllCustomerDetails.Select(c => new Dictionary<string, string>
                {
                    ["Customer ID"] = c.CustomerId.ToString(),
                    ["Customer Name"] = c.CustomerName,
                    ["Email"] = c.EmailAddress,
                    ["Segment"] = c.Segment,
                    ["Purchases"] = c.PurchaseCount.ToString(),
                    ["Total Spent"] = c.TotalSpent.ToString("C2"),
                    ["Loyalty Pts"] = c.LoyaltyPoints.ToString(),
                    ["Last Purchase"] = c.LastPurchaseDate?.ToString("yyyy-MM-dd") ?? "Never"
                }).ToList();
                dto.SummaryText = BuildSummary(dto, $"Total Customers: {dash.TotalCustomers} | New in Period: {dash.NewCustomers} | Repeat Buyers: {dash.RepeatCustomers}");
            }
            else if (reportType.Contains("Purchase History", StringComparison.OrdinalIgnoreCase) || reportType.Contains("Sales", StringComparison.OrdinalIgnoreCase))
            {
                var purchases = await db.Purchases.AsNoTracking()
                    .Include(p => p.Customer)
                    .Include(p => p.PurchaseItems)
                    .Where(p => !p.IsArchived && p.PurchaseDate >= start && p.PurchaseDate <= end)
                    .OrderByDescending(p => p.PurchaseDate)
                    .ToListAsync();

                dto.Columns = new List<string> { "Purchase ID", "Date", "Customer", "Items", "Payment Method", "Total Amount", "Points Earned" };
                dto.Rows = purchases.Select(p => new Dictionary<string, string>
                {
                    ["Purchase ID"] = p.PurchaseId.ToString(),
                    ["Date"] = p.PurchaseDate.ToString("yyyy-MM-dd HH:mm"),
                    ["Customer"] = p.Customer?.FullName ?? $"#{p.CustomerId}",
                    ["Items"] = string.Join("; ", p.PurchaseItems.Select(i => $"{i.Quantity}x {i.ProductName}")),
                    ["Payment Method"] = p.PaymentMethod,
                    ["Total Amount"] = p.TotalAmount.ToString("C2"),
                    ["Points Earned"] = p.PointsEarned.ToString()
                }).ToList();
                dto.SummaryText = BuildSummary(dto, $"Total Purchases: {purchases.Count} | Gross Sales: {purchases.Sum(p => p.TotalAmount):C2} | Avg Frequency: {dash.AveragePurchaseFrequency:0.00}");
            }
            else if (reportType.Contains("Product Preference", StringComparison.OrdinalIgnoreCase))
            {
                var items = await db.Purchases.AsNoTracking()
                    .Include(p => p.PurchaseItems)
                    .Where(p => !p.IsArchived && p.PurchaseDate >= start && p.PurchaseDate <= end)
                    .SelectMany(p => p.PurchaseItems)
                    .ToListAsync();

                var grouped = items
                    .GroupBy(i => i.ProductName)
                    .Select(g => new
                    {
                        ProductName = g.Key,
                        QtySold = g.Sum(x => x.Quantity),
                        OrderCount = g.Count(),
                        Revenue = g.Sum(x => x.SubTotal)
                    })
                    .OrderByDescending(x => x.QtySold)
                    .ToList();

                dto.Columns = new List<string> { "Rank", "Product Name", "Quantity Sold", "Order Appearances", "Total Revenue" };
                dto.Rows = grouped.Select((g, idx) => new Dictionary<string, string>
                {
                    ["Rank"] = (idx + 1).ToString(),
                    ["Product Name"] = g.ProductName,
                    ["Quantity Sold"] = g.QtySold.ToString(),
                    ["Order Appearances"] = g.OrderCount.ToString(),
                    ["Total Revenue"] = g.Revenue.ToString("C2")
                }).ToList();
                dto.SummaryText = BuildSummary(dto, $"Distinct Products Sold: {grouped.Count} | Top Product: {grouped.FirstOrDefault()?.ProductName ?? "N/A"}");
            }
            else if (reportType.Contains("Retention", StringComparison.OrdinalIgnoreCase))
            {
                dto.Columns = new List<string> { "Customer Name", "Email", "Segment", "Total Purchases", "Last Purchase Date", "Days Inactive", "Previous Activity" };
                dto.Rows = dash.AllCustomerDetails
                    .Where(c => c.PurchaseCount > 0)
                    .OrderByDescending(c => c.DaysSinceLastPurchase)
                    .Select(c => new Dictionary<string, string>
                    {
                        ["Customer Name"] = c.CustomerName,
                        ["Email"] = c.EmailAddress,
                        ["Segment"] = c.Segment,
                        ["Total Purchases"] = c.PurchaseCount.ToString(),
                        ["Last Purchase Date"] = c.LastPurchaseDate?.ToString("yyyy-MM-dd") ?? "N/A",
                        ["Days Inactive"] = c.DaysSinceLastPurchase?.ToString() ?? "0",
                        ["Previous Activity"] = c.PreviousActivitySummary
                    }).ToList();
                dto.SummaryText = BuildSummary(dto, $"Retention Rate: {dash.CustomerRetentionRate:0.0}% | Retained: {dash.RetainedCustomerDetails.Count} | Inactive (>{dash.InactivityThresholdDays}d): {dash.InactiveCustomers}");
            }
            else if (reportType.Contains("Support", StringComparison.OrdinalIgnoreCase))
            {
                dto.Columns = new List<string> { "Ticket ID", "Date", "Customer", "Category", "Status", "Message" };
                dto.Rows = dash.SupportRecords.Select(s => new Dictionary<string, string>
                {
                    ["Ticket ID"] = s.CustomerSupportId.ToString(),
                    ["Date"] = s.CreatedAt.ToString("yyyy-MM-dd HH:mm"),
                    ["Customer"] = s.CustomerName,
                    ["Category"] = s.Type,
                    ["Status"] = s.Status,
                    ["Message"] = s.Message
                }).ToList();
                int resolved = dash.SupportRecords.Count(s => s.Status == "Resolved");
                dto.SummaryText = BuildSummary(dto, $"Total Tickets: {dash.SupportRecords.Count} | Resolved: {resolved} | Pending: {dash.SupportRecords.Count - resolved}");
            }
            else
            {
                var promos = await _retentionService.GetSegmentPromotionsAsync();
                dto.Columns = new List<string> { "Promo ID", "Promotion Name", "Target Segment", "Discount", "Start Date", "End Date", "Status", "Targeted", "Converted", "Conversion Rate" };
                dto.Rows = promos.Select(p => new Dictionary<string, string>
                {
                    ["Promo ID"] = p.PromotionId.ToString(),
                    ["Promotion Name"] = p.PromoName,
                    ["Target Segment"] = p.TargetSegment,
                    ["Discount"] = p.DiscountDisplay,
                    ["Start Date"] = p.StartDate.ToString("yyyy-MM-dd"),
                    ["End Date"] = p.EndDate.ToString("yyyy-MM-dd"),
                    ["Status"] = p.ComputedStatus,
                    ["Targeted"] = p.TargetedCustomerCount.ToString(),
                    ["Converted"] = p.ConvertedPurchaseCount.ToString(),
                    ["Conversion Rate"] = $"{p.ConversionRatePercent:0.0}%"
                }).ToList();
                dto.SummaryText = BuildSummary(dto, $"Total Campaigns: {promos.Count} | Total Targeted Customers: {promos.Sum(p => p.TargetedCustomerCount)} | Post-Promo Conversions: {promos.Sum(p => p.ConvertedPurchaseCount)}");
            }

            return dto;
        }

        private static string BuildSummary(GeneratedReportDto dto, string headline)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== {dto.ReportType.ToUpperInvariant()} ({dto.TenantCode}) ===");
            sb.AppendLine($"Period   : {dto.FromDate:MMM dd, yyyy} to {dto.ToDate:MMM dd, yyyy}");
            sb.AppendLine($"Summary  : {headline}");
            sb.AppendLine($"Records  : {dto.Rows.Count}");
            return sb.ToString();
        }
    }
}