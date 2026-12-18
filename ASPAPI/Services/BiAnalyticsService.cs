using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services
{
    public interface IBiAnalyticsService
    {
        Task<ComprehensiveBiDashboardDto> GetComprehensiveDashboardAsync(DateTime? fromDate = null, DateTime? toDate = null, int? inactivityDaysOverride = null);
        Task<bool> UpdateActionStatusAsync(string actionKey, string status);
        Task<int> GetInactivityThresholdAsync();
        Task<BiKpiAnalysisDto> AnalyzeKpiAsync(string metric, DateTime? fromDate = null, DateTime? toDate = null);
    }

    public class BiAnalyticsService : IBiAnalyticsService
    {
        private readonly ITenantContextProvider _tenantProvider;
        private readonly MasterCrmDBContext _masterDb;
        private static readonly HashSet<string> ValidActionStatuses =
            new(StringComparer.Ordinal) { "Pending", "In Progress", "Completed", "Rejected" };

        public BiAnalyticsService(ITenantContextProvider tenantProvider, MasterCrmDBContext masterDb)
        {
            _tenantProvider = tenantProvider;
            _masterDb = masterDb;
        }

        public async Task<int> GetInactivityThresholdAsync()
        {
            var setting = await _masterDb.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(s => s.SettingKey == "InactiveDaysThreshold");
            return int.TryParse(setting?.SettingValue, out int days) && days > 0 ? days : 30;
        }

        public async Task<BiKpiAnalysisDto> AnalyzeKpiAsync(string metric, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var end = (toDate ?? DateTime.UtcNow.Date).Date;
            var start = (fromDate ?? end.AddMonths(-6)).Date;
            if (end < start) throw new ArgumentException("The end date cannot be earlier than the start date.");
            var durationDays = (end - start).Days + 1;
            var previousEnd = start.AddDays(-1);
            var previousStart = previousEnd.AddDays(-durationDays + 1);
            var current = await GetComprehensiveDashboardAsync(start, end);
            var previous = await GetComprehensiveDashboardAsync(previousStart, previousEnd);
            using var tenantDb = _tenantProvider.CreateActiveDbContext();
            var currentPaymentCount = await tenantDb.Payments.AsNoTracking().CountAsync(p => p.PaymentDate >= start && p.PaymentDate < end.AddDays(1) && p.Status != "Voided");
            var previousPaymentCount = await tenantDb.Payments.AsNoTracking().CountAsync(p => p.PaymentDate >= previousStart && p.PaymentDate < previousEnd.AddDays(1) && p.Status != "Voided");

            static decimal Value(ComprehensiveBiDashboardDto d, string key, int paymentCount) => key.Trim().ToLowerInvariant() switch
            {
                "totalcustomers" => d.TotalCustomers,
                "newcustomers" => d.NewCustomers,
                "repeatcustomers" => d.RepeatCustomers,
                "customerretentionrate" or "retentionrate" => d.CustomerRetentionRate,
                "inactivecustomers" => d.InactiveCustomers,
                "averagepurchasefrequency" => d.AveragePurchaseFrequency,
                "productrevenue" or "totalrevenue" => d.ProductDrilldowns.Sum(x => x.TotalRevenue),
                "vipcustomers" => d.AllCustomerDetails.Count(x => string.Equals(x.Segment, "VIP", StringComparison.OrdinalIgnoreCase) || string.Equals(x.Segment, "High-Value", StringComparison.OrdinalIgnoreCase)),
                "paymentvolume" => paymentCount,
                "supporttickets" => d.SupportAnalysis.Sum(x => x.Value),
                "topspenders" => d.AllCustomerDetails.OrderByDescending(x => x.TotalSpent).FirstOrDefault()?.TotalSpent ?? 0m,
                _ => throw new ArgumentException("Unsupported KPI. Supported metrics: TotalRevenue, VipCustomers, PaymentVolume, TopSpenders, TotalCustomers, NewCustomers, RepeatCustomers, CustomerRetentionRate, InactiveCustomers, AveragePurchaseFrequency, ProductRevenue, SupportTickets.")
            };

            var currentValue = Value(current, metric, currentPaymentCount);
            var previousValue = Value(previous, metric, previousPaymentCount);
            var delta = currentValue - previousValue;
            decimal? percent = previousValue == 0 ? null : Math.Round(delta / Math.Abs(previousValue) * 100m, 2);
            var normalized = metric.Trim().ToLowerInvariant();
            var name = normalized switch
            {
                "totalcustomers" => "Total Customers",
                "newcustomers" => "New Customers",
                "repeatcustomers" => "Repeat Customers",
                "customerretentionrate" or "retentionrate" => "Customer Retention Rate",
                "inactivecustomers" => "Inactive Customers",
                "averagepurchasefrequency" => "Average Purchase Frequency",
                "productrevenue" => "Product Revenue",
                "totalrevenue" => "Total Revenue",
                "vipcustomers" => "VIP / Loyal Customers",
                "paymentvolume" => "Payment Transactions",
                "topspenders" => "Top Customer Spend",
                "supporttickets" => "Support Tickets",
                _ => metric
            };
            bool lowerIsBetter = normalized is "inactivecustomers" or "supporttickets";
            bool higherIsBetter = !lowerIsBetter;
            var direction = delta == 0 ? "neutral" : ((delta > 0) == higherIsBetter ? "positive" : "negative");
            string interpretation = delta == 0
                ? $"{name} remained unchanged compared with the previous period."
                : $"{name} {(delta > 0 ? "increased" : "decreased")} by {Math.Abs(delta):N2} compared with the previous period.";
            string observation;
            string action;
            string module;
            switch (normalized)
            {
                case "inactivecustomers":
                    observation = currentValue > previousValue
                        ? "The inactive customer cohort is growing, which can indicate declining engagement."
                        : "The inactive customer cohort is stable or shrinking.";
                    action = currentValue > previousValue
                        ? "Open Retention, review the inactive customer list, and prepare a targeted reactivation promotion for eligible customers."
                        : "Continue monitoring inactive customers and maintain follow-up for customers approaching the inactivity threshold.";
                    module = "Retention";
                    break;
                case "repeatcustomers":
                    observation = currentValue < previousValue
                        ? "Fewer customers are making repeat purchases in the selected period."
                        : "Repeat purchasing is holding or improving.";
                    action = currentValue < previousValue
                        ? "Review customers with one recent purchase and create a repeat-purchase campaign with a clearly defined audience."
                        : "Maintain the retention activities that encourage repeat purchases and compare results next period.";
                    module = "Retention";
                    break;
                case "customerretentionrate":
                case "retentionrate":
                    observation = currentValue < previousValue
                        ? "Retention has declined compared with the same-length prior period."
                        : "Retention has held steady or improved.";
                    action = currentValue < previousValue
                        ? "Inspect at-risk and inactive customer records, then create a targeted retention offer rather than a broad discount."
                        : "Maintain existing engagement strategies and monitor repeat purchase behavior.";
                    module = "Retention";
                    break;
                case "newcustomers":
                    observation = currentValue < previousValue
                        ? "New customer acquisition is lower than in the previous period."
                        : "New customer acquisition is stable or improving.";
                    action = "Review customer acquisition channels and consider a first-purchase campaign for eligible new customers.";
                    module = "Promotion";
                    break;
                case "totalrevenue":
                case "productrevenue":
                    observation = currentValue < previousValue
                        ? "Revenue from the leading products is lower than in the previous period."
                        : "Revenue from the leading products is stable or improving.";
                    action = "Review the highest-performing products and create a targeted promotion for relevant customer segments.";
                    module = "Promotion";
                    break;
                case "paymentvolume":
                    observation = currentValue > previousValue
                        ? "The number of recorded payment transactions increased in the selected period."
                        : "The number of recorded payment transactions is stable or lower than the previous period.";
                    action = "Compare payment volume with purchase count and sales value; investigate any gap between completed purchases and recorded payments.";
                    module = "Payments";
                    break;
                case "vipcustomers":
                    observation = currentValue > previousValue
                        ? "The number of VIP and high-value customers increased."
                        : "The VIP and high-value customer count is stable or lower.";
                    action = "Review high-value customer purchase frequency and maintain engagement with targeted retention offers.";
                    module = "Retention";
                    break;
                case "topspenders":
                    observation = currentValue > previousValue
                        ? "The highest customer lifetime spend represented in the selected dataset increased."
                        : "The highest customer spend represented in the selected dataset is stable or lower.";
                    action = "Review the leading customer's recent purchase history and avoid relying on a single high-spending customer for revenue stability.";
                    module = "Customer Purchases";
                    break;
                case "supporttickets":
                    observation = currentValue > previousValue
                        ? "Support ticket volume has increased and may indicate a service issue."
                        : "Support ticket volume is stable or decreasing.";
                    action = "Review recent support records, identify repeated complaint types, and address the underlying service issue.";
                    module = "Customer Support";
                    break;
                case "averagepurchasefrequency":
                    observation = currentValue < previousValue
                        ? "Average purchase frequency has declined."
                        : "Average purchase frequency is stable or improving.";
                    action = "Review customer purchase intervals and target customers whose repeat-purchase activity has slowed.";
                    module = "Retention";
                    break;
                default:
                    observation = "The overall customer base changed compared with the previous period.";
                    action = "Review customer segments and transaction trends before changing marketing activity.";
                    module = "Customers";
                    break;
            }

            return new BiKpiAnalysisDto
            {
                MetricKey = metric,
                MetricName = name,
                CurrentValue = currentValue,
                PreviousValue = previousValue,
                ChangeValue = delta,
                ChangePercent = percent,
                Unit = normalized is "customerretentionrate" or "retentionrate" ? "percent" : "number",
                Direction = direction,
                Interpretation = interpretation,
                BusinessObservation = observation,
                RecommendedAction = action,
                RelatedModule = module,
                FromDate = start,
                ToDate = end,
                PreviousFromDate = previousStart,
                PreviousToDate = previousEnd
            };
        }

        public async Task<bool> UpdateActionStatusAsync(string actionKey, string status)
        {
            if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
                throw new UnauthorizedAccessException("Only Managers or Admins can update BI action statuses.");

            if (!ValidActionStatuses.Contains(status))
                throw new ArgumentException("Status must be Pending, In Progress, Completed, or Rejected.");

            using var db = _tenantProvider.CreateActiveDbContext();
            var existing = await db.BiActionRecords.FirstOrDefaultAsync(x => x.ActionKey == actionKey);
            if (existing == null)
            {
                db.BiActionRecords.Add(new BiActionRecord
                {
                    ActionKey = actionKey,
                    Status = status,
                    UpdatedBy = _tenantProvider.CurrentActor,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.Status = status;
                existing.UpdatedBy = _tenantProvider.CurrentActor;
                existing.UpdatedAt = DateTime.UtcNow;
            }

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = _tenantProvider.CurrentTenant,
                EntityType = "BIAction",
                EntityId = 0,
                EntityName = actionKey,
                Action = "StatusUpdated",
                Reason = $"Marked BI Recommended Action '{actionKey}' as {status}",
                PerformedBy = _tenantProvider.CurrentActor,
                ActorRole = _tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow,
                SyncId = Guid.NewGuid()
            });

            await db.SaveChangesAsync();
            return true;
        }

        public async Task<ComprehensiveBiDashboardDto> GetComprehensiveDashboardAsync(
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? inactivityDaysOverride = null)
        {
            using var db = _tenantProvider.CreateActiveDbContext();
            var now = DateTime.UtcNow;
            var start = (fromDate ?? now.AddMonths(-6)).Date;
            var endDate = (toDate ?? now).Date;
            if (endDate < start)
                throw new ArgumentException("The BI end date cannot be earlier than the start date.");
            if ((endDate - start).TotalDays > 3660)
                throw new ArgumentException("The BI reporting range cannot exceed 10 years.");
            var end = endDate.AddDays(1).AddTicks(-1);
            int inactiveThreshold = inactivityDaysOverride is > 0
                ? inactivityDaysOverride.Value
                : await GetInactivityThresholdAsync();

            var customers = await db.Customers.AsNoTracking()
                .Where(c => !c.IsArchived)
                .ToListAsync();

            // Load only purchases in the reporting window — not the whole table.
            var allPurchasesInRange = await db.Purchases.AsNoTracking()
                .Include(p => p.PurchaseItems)
                .Where(p => !p.IsArchived && p.PurchaseDate >= start && p.PurchaseDate <= end)
                .ToListAsync();

            // Lightweight projection of historical purchases (last-purchase / total spend).
            var historicalSummary = await db.Purchases.AsNoTracking()
                .Where(p => !p.IsArchived)
                .GroupBy(p => p.CustomerId)
                .Select(g => new
                {
                    CustomerId = g.Key,
                    Count = g.Count(),
                    TotalSpent = g.Sum(x => x.TotalAmount),
                    LastPurchaseDate = g.Max(x => x.PurchaseDate)
                })
                .ToListAsync();

            var historicalByCustomer = historicalSummary.ToDictionary(x => x.CustomerId);

            var supports = await db.CustomerSupports.AsNoTracking()
                .Where(s => !s.IsArchived && s.CreatedAt >= start && s.CreatedAt <= end)
                .ToListAsync();

            var actionRecords = await db.BiActionRecords.AsNoTracking()
                .ToDictionaryAsync(a => a.ActionKey, a => a.Status);

            var periodPurchasesByCustomer = allPurchasesInRange
                .GroupBy(p => p.CustomerId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.PurchaseDate).ToList());

            var profiles = new List<BiCustomerDetailDto>();
            foreach (var c in customers)
            {
                historicalByCustomer.TryGetValue(c.CustomerId, out var hist);
                int totalCount = hist?.Count ?? 0;
                decimal totalSpent = hist?.TotalSpent ?? 0m;
                DateTime? lastPurchase = hist?.LastPurchaseDate;
                int? daysSinceLast = lastPurchase.HasValue
                    ? (int)Math.Floor((now.Date - lastPurchase.Value.Date).TotalDays)
                    : (int?)null;

                string segment;
                if (totalCount == 0)
                {
                    segment = (now.Date - c.CreatedAt.Date).TotalDays <= inactiveThreshold
                        ? "New"
                        : "Never Purchased";
                }
                else if (daysSinceLast is int d && d > inactiveThreshold)
                {
                    segment = "Inactive";
                }
                else if (totalCount >= 5 || totalSpent >= 50m)
                {
                    segment = "High-Value";
                }
                else if (totalCount >= 2)
                {
                    segment = "Regular";
                }
                else
                {
                    segment = "New";
                }

                string prevActivity = "No purchases recorded yet";
                if (totalCount > 0 && periodPurchasesByCustomer.TryGetValue(c.CustomerId, out var recent) && recent.Count > 0)
                {
                    var items = recent.First().PurchaseItems
                        .Select(i => $"{i.Quantity}x {i.ProductName}");
                    prevActivity = $"{totalCount} purchase(s), Total {totalSpent:C2} (Last: {string.Join(", ", items)})";
                }

                profiles.Add(new BiCustomerDetailDto
                {
                    CustomerId = c.CustomerId,
                    CustomerName = c.FullName,
                    EmailAddress = c.EmailAddress,
                    Segment = segment,
                    PurchaseCount = totalCount,
                    TotalSpent = totalSpent,
                    LoyaltyPoints = c.LoyaltyPoints,
                    RegisteredAt = c.CreatedAt,
                    LastPurchaseDate = lastPurchase,
                    DaysSinceLastPurchase = daysSinceLast,
                    PreviousActivitySummary = prevActivity
                });
            }

            int totalCustomers = profiles.Count;
            var newCustomerList = profiles
                .Where(p => p.RegisteredAt >= start && p.RegisteredAt <= end)
                .OrderByDescending(p => p.RegisteredAt)
                .ToList();

            var repeatCustomerList = profiles
                .Where(p => periodPurchasesByCustomer.TryGetValue(p.CustomerId, out var pp) && pp.Count >= 2)
                .OrderByDescending(p => p.PurchaseCount)
                .ToList();

            var inactiveCustomerList = profiles
                .Where(p => p.Segment == "Inactive")
                .OrderByDescending(p => p.DaysSinceLastPurchase)
                .ToList();

            var neverPurchasedList = profiles
                .Where(p => p.Segment == "Never Purchased")
                .OrderBy(p => p.RegisteredAt)
                .ToList();

            var buyingCustomers = profiles.Where(p => p.PurchaseCount >= 1).ToList();
            var retainedCustomers = buyingCustomers
                .Where(p => p.PurchaseCount >= 2 && p.Segment != "Inactive")
                .OrderByDescending(p => p.PurchaseCount)
                .ToList();

            decimal retentionRate = buyingCustomers.Count > 0
                ? Math.Round((decimal)retainedCustomers.Count / buyingCustomers.Count * 100m, 1)
                : 0m;

            int activeBuyersInPeriod = periodPurchasesByCustomer.Count;
            decimal avgFrequency = activeBuyersInPeriod > 0
                ? Math.Round((decimal)allPurchasesInRange.Count / activeBuyersInPeriod, 2)
                : 0m;

            var monthBuckets = BuildMonthSequence(start, end);
            var growthPoints = monthBuckets.Select(m =>
            {
                int count = customers.Count(c => c.CreatedAt.Year == m.Year && c.CreatedAt.Month == m.Month);
                return new ChartPointDto
                {
                    Label = m.ToString("MMM yyyy"),
                    Value = count,
                    SecondaryCount = count,
                    DetailSummary = $"{count} new customer(s) registered in {m:MMMM yyyy}"
                };
            }).ToList();

            string[] mainSegments = { "New", "Regular", "High-Value", "Inactive", "Never Purchased" };
            int segmentedTotal = Math.Max(1, profiles.Count);
            var segmentationPoints = mainSegments.Select(seg =>
            {
                int count = profiles.Count(p => p.Segment == seg);
                decimal pct = Math.Round((decimal)count / segmentedTotal * 100m, 1);
                return new ChartPointDto
                {
                    Label = seg,
                    Value = count,
                    SecondaryCount = (int)Math.Round(pct),
                    DetailSummary = $"{seg}: {count} customer(s) ({pct}%)"
                };
            }).ToList();

            var freqBuckets = new[]
            {
                new { Label = "0 Purchases", Count = profiles.Count(p => p.PurchaseCount == 0) },
                new { Label = "1 Purchase", Count = profiles.Count(p => p.PurchaseCount == 1) },
                new { Label = "2–3 Purchases", Count = profiles.Count(p => p.PurchaseCount is >= 2 and <= 3) },
                new { Label = "4–6 Purchases", Count = profiles.Count(p => p.PurchaseCount is >= 4 and <= 6) },
                new { Label = "7+ Purchases", Count = profiles.Count(p => p.PurchaseCount >= 7) }
            };
            var frequencyPoints = freqBuckets.Select(b => new ChartPointDto
            {
                Label = b.Label,
                Value = b.Count,
                SecondaryCount = b.Count,
                DetailSummary = $"{b.Count} customer(s) with {b.Label.ToLowerInvariant()}"
            }).ToList();

            var customerLookup = customers.ToDictionary(c => c.CustomerId, c => c.FullName);
            var productGroups = allPurchasesInRange
                .SelectMany(p => p.PurchaseItems.Select(i => new { Purchase = p, Item = i }))
                .GroupBy(x => new { x.Item.ProductId, x.Item.ProductName })
                .Select(g => new BiProductDrilldownDto
                {
                    ProductId = g.Key.ProductId,
                    ProductName = g.Key.ProductName,
                    TotalQuantity = g.Sum(x => x.Item.Quantity),
                    TotalRevenue = g.Sum(x => x.Item.SubTotal),
                    Purchases = g.OrderByDescending(x => x.Purchase.PurchaseDate)
                        .Select(x => new BiProductPurchaseRowDto
                        {
                            PurchaseId = x.Purchase.PurchaseId,
                            CustomerName = customerLookup.TryGetValue(x.Purchase.CustomerId, out var cn) ? cn : $"Customer #{x.Purchase.CustomerId}",
                            Quantity = x.Item.Quantity,
                            SubTotal = x.Item.SubTotal,
                            PurchaseDate = x.Purchase.PurchaseDate
                        }).ToList()
                })
                .OrderByDescending(x => x.TotalQuantity)
                .Take(5)
                .ToList();

            var topProductPoints = productGroups.Select(p => new ChartPointDto
            {
                Label = p.ProductName,
                Value = p.TotalQuantity,
                SecondaryCount = p.Purchases.Count,
                DetailSummary = $"{p.ProductName}: {p.TotalQuantity} unit(s) sold ({p.TotalRevenue:C2})"
            }).ToList();

            // Retention trend uses historical summary — no full-table Include.
            var retentionTrend = monthBuckets.Select(m =>
            {
                var monthEnd = new DateTime(m.Year, m.Month, DateTime.DaysInMonth(m.Year, m.Month), 23, 59, 59, DateTimeKind.Utc);
                int retained = historicalSummary.Count(b => b.Count >= 2 && (monthEnd.Date - b.LastPurchaseDate.Date).TotalDays <= inactiveThreshold);
                int churned = historicalSummary.Count(b => (monthEnd.Date - b.LastPurchaseDate.Date).TotalDays > inactiveThreshold);
                decimal rate = historicalSummary.Count > 0
                    ? Math.Round((decimal)retained / historicalSummary.Count * 100m, 1)
                    : 0m;

                return new BiRetentionTrendPointDto
                {
                    MonthLabel = m.ToString("MMM yyyy"),
                    RetainedCustomers = retained,
                    ChurnedCustomers = churned,
                    RetentionRatePercent = rate
                };
            }).ToList();

            string[] supportTypes = { "Inquiry", "Complaint", "Feedback" };
            var supportPoints = supportTypes.Select(t =>
            {
                int count = supports.Count(s => s.Type.Equals(t, StringComparison.OrdinalIgnoreCase));
                int pending = supports.Count(s => s.Type.Equals(t, StringComparison.OrdinalIgnoreCase) && s.Status != "Resolved");
                return new ChartPointDto
                {
                    Label = t,
                    Value = count,
                    SecondaryCount = pending,
                    DetailSummary = $"{t}: {count} total ({pending} pending)"
                };
            }).ToList();

            var supportRecords = supports
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new BiSupportRecordDto
                {
                    CustomerSupportId = s.CustomerSupportId,
                    CustomerName = s.CustomerName,
                    Type = s.Type,
                    Message = s.Message,
                    Status = s.Status,
                    CreatedAt = s.CreatedAt
                }).ToList();

            int complaintCount = supports.Count(s => s.Type.Equals("Complaint", StringComparison.OrdinalIgnoreCase));
            string topProdName = productGroups.FirstOrDefault()?.ProductName ?? "Top Coffee Items";
            int topProdQty = productGroups.FirstOrDefault()?.TotalQuantity ?? 0;

            var actions = new List<BiRecommendedActionDto>
            {
                new()
                {
                    ActionKey = "REENGAGE_INACTIVE",
                    Title = "Action 1: Re-engage Inactive Customers",
                    BiFinding = $"{inactiveCustomerList.Count} customer(s) have not made a purchase within the {inactiveThreshold}-day inactivity period.",
                    RecommendedAction = "Create a targeted comeback promotion for inactive customers.",
                    Reason = "A growing inactive cohort represents customers at risk of churn; reactivation is a measurable retention opportunity.",
                    SupportingEvidence = $"{inactiveCustomerList.Count} inactive customer record(s); inactivity threshold: {inactiveThreshold} days. See InactiveCustomerDetails for customer IDs and last-purchase dates.",
                    ExpectedOutcome = "Increase reactivated customers and repeat purchases; evaluate against the same-length prior period.",
                    Status = actionRecords.TryGetValue("REENGAGE_INACTIVE", out var s1) ? s1 : "Pending",
                    DrilldownType = "InactiveCustomers"
                },
                new()
                {
                    ActionKey = "REWARD_LOYAL",
                    Title = "Action 2: Reward Loyal Customers",
                    BiFinding = $"{repeatCustomerList.Count} repeat customer(s) consistently made multiple purchases in this period.",
                    RecommendedAction = "Offer bonus loyalty rewards or exclusive High-Value/Regular member perks.",
                    Reason = "Customers with repeat purchase history have demonstrated engagement and may respond to recognition.",
                    SupportingEvidence = $"{repeatCustomerList.Count} customer(s) made at least two purchases in the selected reporting window. See RepeatCustomerDetails.",
                    ExpectedOutcome = "Improve repeat-purchase frequency and loyalty engagement without issuing unapproved rewards.",
                    Status = actionRecords.TryGetValue("REWARD_LOYAL", out var s2) ? s2 : "Pending",
                    DrilldownType = "RepeatCustomers"
                },
                new()
                {
                    ActionKey = "IMPROVE_SERVICE",
                    Title = "Action 3: Improve Customer Service",
                    BiFinding = $"{complaintCount} customer complaint(s) recorded ({supports.Count(s => s.Status != "Resolved")} unresolved support ticket(s)).",
                    RecommendedAction = "Review complaint details and resolve pending service bottlenecks.",
                    Reason = "Unresolved complaints can signal service friction that may contribute to customer attrition.",
                    SupportingEvidence = $"{complaintCount} complaint(s) and {supports.Count(s => s.Status != "Resolved")} unresolved support record(s) in the selected period. See SupportRecords.",
                    ExpectedOutcome = "Reduce unresolved support volume and improve service recovery.",
                    Status = actionRecords.TryGetValue("IMPROVE_SERVICE", out var s3) ? s3 : "Pending",
                    DrilldownType = "Complaints"
                },
                new()
                {
                    ActionKey = "PROMOTE_PREFERRED",
                    Title = "Action 4: Promote Preferred Products",
                    BiFinding = $"'{topProdName}' leads demand with {topProdQty} unit(s) sold among top preferred products.",
                    RecommendedAction = $"Launch a bundle or featured promotion highlighting {topProdName}.",
                    Reason = "The leading product has the highest recorded unit demand in the selected period.",
                    SupportingEvidence = $"{topProdName}: {topProdQty} unit(s), {productGroups.FirstOrDefault()?.TotalRevenue ?? 0m:C2} recorded item revenue. See ProductDrilldowns.",
                    ExpectedOutcome = "Test whether a product-focused offer improves product revenue or basket size versus a comparable baseline.",
                    Status = actionRecords.TryGetValue("PROMOTE_PREFERRED", out var s4) ? s4 : "Pending",
                    DrilldownType = "TopProducts"
                }
            };

            return new ComprehensiveBiDashboardDto
            {
                TenantCode = _tenantProvider.CurrentTenant,
                InactivityThresholdDays = inactiveThreshold,
                FromDate = start,
                ToDate = end,
                TotalCustomers = totalCustomers,
                NewCustomers = newCustomerList.Count,
                RepeatCustomers = repeatCustomerList.Count,
                CustomerRetentionRate = retentionRate,
                InactiveCustomers = inactiveCustomerList.Count,
                AveragePurchaseFrequency = avgFrequency,
                AllCustomerDetails = profiles.OrderBy(p => p.CustomerName).ToList(),
                NewCustomerDetails = newCustomerList,
                RepeatCustomerDetails = repeatCustomerList,
                RetainedCustomerDetails = retainedCustomers,
                InactiveCustomerDetails = inactiveCustomerList,
                NeverPurchasedDetails = neverPurchasedList,
                CustomerGrowthOverTime = growthPoints,
                CustomerSegmentation = segmentationPoints,
                PurchaseFrequencyDistribution = frequencyPoints,
                MostPreferredProducts = topProductPoints,
                RetentionVsLossTrend = retentionTrend,
                SupportAnalysis = supportPoints,
                ProductDrilldowns = productGroups,
                SupportRecords = supportRecords,
                RecommendedActions = actions
            };
        }

        private static List<DateTime> BuildMonthSequence(DateTime start, DateTime end)
        {
            var list = new List<DateTime>();
            var cursor = new DateTime(start.Year, start.Month, 1);
            var last = new DateTime(end.Year, end.Month, 1);
            while (cursor <= last)
            {
                list.Add(cursor);
                cursor = cursor.AddMonths(1);
            }
            if (list.Count == 0)
                list.Add(new DateTime(end.Year, end.Month, 1));
            return list;
        }
    }
}