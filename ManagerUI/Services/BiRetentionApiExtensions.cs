using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using ManagerUI.UI.Staff;

namespace ManagerUI.Services
{
    public partial class ApiService
    {
        private static readonly JsonSerializerOptions _biJsonOpts = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public async Task<List<PurchaseReportRowDto>> GetPurchasesReportListAsync(DateTime? fromDate = null, DateTime? toDate = null)
        {
            var url = "manager/purchases";
            var query = new List<string>();
            if (fromDate.HasValue) query.Add($"fromDate={Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd"))}");
            if (toDate.HasValue) query.Add($"toDate={Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd"))}");
            if (query.Count > 0) url += "?" + string.Join("&", query);
            using var res = await _http.GetAsync(url);
            var raw = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException($"GET manager/purchases failed ({(int)res.StatusCode} {res.ReasonPhrase}): {raw}");

            if (string.IsNullOrWhiteSpace(raw))
                return new();

            using var doc = JsonDocument.Parse(raw);
            var arrayElement = ExtractJsonArray(doc.RootElement, "data", "items", "purchases", "rows", "result");
            if (arrayElement is null)
                return new();

            var list = new List<PurchaseReportRowDto>();
            foreach (var item in arrayElement.Value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                var customerName = ReadNestedCustomerName(item);
                list.Add(new PurchaseReportRowDto
                {
                    PurchaseId = ReadInt(item, "purchaseId", "id"),
                    CustomerId = ReadInt(item, "customerId"),
                    CustomerName = string.IsNullOrWhiteSpace(customerName) ? "Walk-in" : customerName,
                    ProductSummary = ReadString(item, "productSummary", "itemsSummary", "itemSummary", "productsSummary", "summary"),
                    Quantity = ReadInt(item, "quantity", "totalQuantity", "itemCount"),
                    TotalAmount = ReadDecimal(item, "totalAmount", "amount", "total"),
                    PurchaseDate = ReadDateTime(item, "purchaseDate", "createdAt", "date")
                });
            }

            return list;
        }

        public async Task<List<PaymentReportRowDto>> GetPaymentsReportListAsync(DateTime? fromDate = null, DateTime? toDate = null)
        {
            var url = "manager/payments";
            var query = new List<string>();
            if (fromDate.HasValue) query.Add($"fromDate={Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd"))}");
            if (toDate.HasValue) query.Add($"toDate={Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd"))}");
            if (query.Count > 0) url += "?" + string.Join("&", query);
            using var res = await _http.GetAsync(url);
            var raw = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException($"GET manager/payments failed ({(int)res.StatusCode} {res.ReasonPhrase}): {raw}");

            if (string.IsNullOrWhiteSpace(raw))
                return new();

            using var doc = JsonDocument.Parse(raw);
            var arrayElement = ExtractJsonArray(doc.RootElement, "data", "items", "payments", "rows", "result");
            if (arrayElement is null)
                return new();

            var list = new List<PaymentReportRowDto>();
            foreach (var item in arrayElement.Value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                var customerName = ReadNestedCustomerName(item);
                var status = ReadString(item, "status", "paymentStatus");

                list.Add(new PaymentReportRowDto
                {
                    PaymentId = ReadInt(item, "paymentId", "id"),
                    CustomerName = string.IsNullOrWhiteSpace(customerName) ? "Walk-in" : customerName,
                    PaymentMethod = ReadString(item, "paymentMethod", "method", "paymentType"),
                    Amount = ReadDecimal(item, "amountPaid", "amount", "totalAmount", "paidAmount", "total"),
                    Status = string.IsNullOrWhiteSpace(status) ? "Completed" : status,
                    PaymentDate = ReadDateTime(item, "paymentDate", "paidAt", "createdAt", "transactionDate", "date")
                });
            }

            return list;
        }

        public async Task<List<ProductReportRowDto>> GetProductsReportListAsync()
        {
            using var res = await _http.GetAsync("manager/products");
            var raw = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException($"GET manager/products failed ({(int)res.StatusCode} {res.ReasonPhrase}): {raw}");

            if (string.IsNullOrWhiteSpace(raw))
                return new();

            using var doc = JsonDocument.Parse(raw);
            var arrayElement = ExtractJsonArray(doc.RootElement, "data", "items", "products", "rows", "result");
            if (arrayElement is null)
                return new();

            var list = new List<ProductReportRowDto>();
            foreach (var item in arrayElement.Value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;

                list.Add(new ProductReportRowDto
                {
                    ProductId = ReadInt(item, "productId", "id"),
                    ProductName = ReadString(item, "productName", "name"),
                    Category = ReadString(item, "category", "categoryName"),
                    Price = ReadDecimal(item, "price", "unitPrice"),
                    Stock = ReadInt(item, "stock", "stockQuantity", "quantity"),
                    IsAvailable = ReadBool(item, true, "isAvailable", "isActive", "active")
                });
            }

            return list;
        }

        public async Task<List<SupportTicketRowDto>> GetSupportTicketsNormalizedAsync()
        {
            using var res = await _http.GetAsync("manager/customer-support");
            if (!res.IsSuccessStatusCode) return new();
            return await res.Content.ReadFromJsonAsync<List<SupportTicketRowDto>>(_biJsonOpts) ?? new();
        }

        public async Task<ReportFilterOptionsDto> GetReportFilterOptionsAsync()
        {
            using var res = await _http.GetAsync("manager/reports/filter-options");
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<ReportFilterOptionsDto>(_biJsonOpts)) ?? new ReportFilterOptionsDto();
        }

        public async Task<GeneratedReportDto> GetStructuredReportAsync(
            string reportType,
            DateTime? from = null,
            DateTime? to = null,
            string? customer = null,
            string? reward = null,
            string? activityType = null,
            string? status = null,
            string? issuedBy = null)
        {
            var query = new List<string> { $"type={Uri.EscapeDataString(reportType)}" };
            if (from.HasValue) query.Add($"fromDate={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-dd"))}");
            if (to.HasValue) query.Add($"toDate={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-dd"))}");
            if (!string.IsNullOrWhiteSpace(customer)) query.Add($"customer={Uri.EscapeDataString(customer.Trim())}");
            if (!string.IsNullOrWhiteSpace(reward)) query.Add($"reward={Uri.EscapeDataString(reward.Trim())}");
            if (!string.IsNullOrWhiteSpace(activityType)) query.Add($"activityType={Uri.EscapeDataString(activityType.Trim())}");
            if (!string.IsNullOrWhiteSpace(status)) query.Add($"status={Uri.EscapeDataString(status.Trim())}");
            if (!string.IsNullOrWhiteSpace(issuedBy)) query.Add($"issuedBy={Uri.EscapeDataString(issuedBy.Trim())}");

            using var res = await _http.GetAsync("manager/reports/data?" + string.Join("&", query));
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<GeneratedReportDto>(_biJsonOpts)) ?? new GeneratedReportDto();
        }

        public async Task<ReportDetailDto> GetReportRecordDetailsAsync(
            string reportType,
            string recordKey,
            DateTime? from = null,
            DateTime? to = null)
        {
            var query = new List<string>
            {
                $"type={Uri.EscapeDataString(reportType)}",
                $"recordKey={Uri.EscapeDataString(recordKey)}"
            };
            if (from.HasValue) query.Add($"fromDate={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-dd"))}");
            if (to.HasValue) query.Add($"toDate={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-dd"))}");

            using var res = await _http.GetAsync("manager/reports/details?" + string.Join("&", query));
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<ReportDetailDto>(_biJsonOpts)) ?? new ReportDetailDto();
        }

        public async Task<List<CustomerSimpleDto>> GetCustomersListAsync()
        {
            using var res = await _http.GetAsync("manager/retention/customers");
            if (res.IsSuccessStatusCode)
            {
                var list = await res.Content.ReadFromJsonAsync<List<CustomerSimpleDto>>(_biJsonOpts);
                if (list != null) return list;
            }
            return new List<CustomerSimpleDto>();
        }

        public async Task<List<RetentionCatalogItemDto>> GetRetentionCatalogAsync()
        {
            using var res = await _http.GetAsync("manager/retention/catalog");
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<List<RetentionCatalogItemDto>>(_biJsonOpts)) ?? new();
        }

        public async Task<IssueRewardResultDto> IssueRewardAsync(IssueRewardRequestDto request)
        {
            using var res = await _http.PostAsJsonAsync("manager/retention/rewards/issue", request);
            if (!res.IsSuccessStatusCode)
                throw new InvalidOperationException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<IssueRewardResultDto>(_biJsonOpts)) ?? new IssueRewardResultDto();
        }

        public async Task<List<RewardAuditRecordDto>> GetRewardAuditAsync(
            string? search = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            string? reward = null,
            string? issuedBy = null)
        {
            var query = new List<string>();
            if (!string.IsNullOrWhiteSpace(search)) query.Add($"search={Uri.EscapeDataString(search.Trim())}");
            if (fromDate.HasValue) query.Add($"fromDate={Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd"))}");
            if (toDate.HasValue) query.Add($"toDate={Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd"))}");
            if (!string.IsNullOrWhiteSpace(reward) && !reward.Equals("All", StringComparison.OrdinalIgnoreCase))
                query.Add($"reward={Uri.EscapeDataString(reward.Trim())}");
            if (!string.IsNullOrWhiteSpace(issuedBy) && !issuedBy.Equals("All", StringComparison.OrdinalIgnoreCase))
                query.Add($"issuedBy={Uri.EscapeDataString(issuedBy.Trim())}");

            string url = "manager/retention/audit" + (query.Count > 0 ? "?" + string.Join("&", query) : string.Empty);
            using var res = await _http.GetAsync(url);
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<List<RewardAuditRecordDto>>(_biJsonOpts)) ?? new();
        }

        public async Task<List<LoyaltyRewardDto>> GetLoyaltyRewardsAsync()
        {
            using var res = await _http.GetAsync("manager/retention/rewards");
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<List<LoyaltyRewardDto>>(_biJsonOpts)) ?? new();
        }

        public async Task SaveLoyaltyRewardAsync(LoyaltyRewardRequestDto req, int? id = null)
        {
            using var res = id is > 0
                ? await _http.PutAsJsonAsync($"manager/retention/rewards/{id.Value}", req)
                : await _http.PostAsJsonAsync("manager/retention/rewards", req);
            if (!res.IsSuccessStatusCode)
                throw new InvalidOperationException(await ExtractErrorMessageAsync(res));
        }

        public async Task<List<PromotionRowDto>> GetPromotionsNormalizedAsync()
        {
            var promos = await GetSegmentPromotionsAsync();
            return promos.Select(p => new PromotionRowDto
            {
                PromotionId = p.PromotionId,
                PromotionName = p.PromoName,
                TargetSegment = p.TargetSegment,
                DiscountOffer = p.DiscountDisplay,
                Description = p.Description,
                Status = p.ComputedStatus,
                IsActive = p.IsActive && string.Equals(p.ComputedStatus, "Active", StringComparison.OrdinalIgnoreCase),
                TargetedCount = p.TargetedCustomerCount,
                ConversionRate = p.ConversionRatePercent
            }).ToList();
        }

        public async Task CreatePromotionNormalizedAsync(string name, string segment, string offer, string status, int targetedCount = 0)
        {
            await CreateSegmentPromotionAsync(new SegmentPromotionRequestDto
            {
                PromoName = name,
                Description = offer,
                ReasonForCreation = "Not supplied by the legacy promotion workflow.",
                SupportingEvidence = "No BI evidence was attached by the legacy workflow.",
                StrategicObjective = "Not specified by the legacy promotion workflow.",
                DiscountDisplay = offer,
                DiscountPercent = 0,
                TargetSegment = string.IsNullOrWhiteSpace(segment) ? "All" : segment,
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(30),
                IsActive = string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase)
            });
        }

        public async Task UpdatePromotionNormalizedAsync(int promotionId, string name, string description, bool isActive)
        {
            await UpdateSegmentPromotionAsync(promotionId, new SegmentPromotionRequestDto
            {
                PromoName = name,
                Description = description,
                ReasonForCreation = "Not supplied by the legacy promotion workflow.",
                SupportingEvidence = "No BI evidence was attached by the legacy workflow.",
                StrategicObjective = "Not specified by the legacy promotion workflow.",
                DiscountDisplay = description,
                DiscountPercent = 0,
                TargetSegment = "All",
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(30),
                IsActive = isActive
            });
        }

        public async Task<List<SegmentPromotionDto>> GetSegmentPromotionsAsync()
        {
            using var res = await _http.GetAsync("manager/retention/promotions");
            if (!res.IsSuccessStatusCode)
                throw new HttpRequestException(await ExtractErrorMessageAsync(res));
            return (await res.Content.ReadFromJsonAsync<List<SegmentPromotionDto>>(_biJsonOpts)) ?? new();
        }

        public async Task CreateSegmentPromotionAsync(SegmentPromotionRequestDto req)
        {
            using var res = await _http.PostAsJsonAsync("manager/retention/promotions", req);
            if (!res.IsSuccessStatusCode) throw new InvalidOperationException(await ExtractErrorMessageAsync(res));
        }

        public async Task UpdateSegmentPromotionAsync(int promotionId, SegmentPromotionRequestDto req)
        {
            using var res = await _http.PutAsJsonAsync($"manager/retention/promotions/{promotionId}", req);
            if (!res.IsSuccessStatusCode) throw new InvalidOperationException(await ExtractErrorMessageAsync(res));
        }

        public async Task CreateReengagementCampaignAsync(SegmentPromotionRequestDto req)
        {
            using var res = await _http.PostAsJsonAsync("manager/retention/reengagement", req);
            if (!res.IsSuccessStatusCode) throw new InvalidOperationException(await ExtractErrorMessageAsync(res));
        }

        public async Task SaveSupportTicketNormalizedAsync(int id, int customerId, string type, string message, string status)
        {
            var payload = new { SupportId = id, CustomerSupportId = id, CustomerId = customerId, Type = type, Message = message, Status = status };
            var url = id > 0 ? $"manager/customer-support/{id}" : "manager/customer-support";
            using var res = id > 0 ? await _http.PutAsJsonAsync(url, payload) : await _http.PostAsJsonAsync(url, payload);
            res.EnsureSuccessStatusCode();
        }

        public async Task LogTenantAuditAsync(string entityType, int entityId, string entityName, string action, string reason)
        {
            await Task.CompletedTask;
        }

        public async Task<BiKpiAnalysisClientDto> AnalyzeBiKpiAsync(string metric, DateTime fromDate, DateTime toDate)
        {
            var url = $"manager/bi/analysis?metric={Uri.EscapeDataString(metric)}&fromDate={Uri.EscapeDataString(fromDate.ToString("yyyy-MM-dd"))}&toDate={Uri.EscapeDataString(toDate.ToString("yyyy-MM-dd"))}";
            using var res = await _http.GetAsync(url);
            var raw = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode) throw new HttpRequestException(raw);
            return JsonSerializer.Deserialize<BiKpiAnalysisClientDto>(raw, _biJsonOpts) ?? new();
        }

        public async Task<ComprehensiveBiDashboardDto> GetComprehensiveBiDashboardAsync(DateTime? from = null, DateTime? to = null, int? inactiveDays = null)
        {
            var query = new List<string>();
            if (from.HasValue) query.Add($"fromDate={Uri.EscapeDataString(from.Value.ToString("yyyy-MM-dd"))}");
            if (to.HasValue) query.Add($"toDate={Uri.EscapeDataString(to.Value.ToString("yyyy-MM-dd"))}");
            if (inactiveDays is > 0) query.Add($"inactiveDays={inactiveDays.Value}");
            string url = "manager/bi/dashboard" + (query.Count > 0 ? "?" + string.Join("&", query) : "");

            using var res = await _http.GetAsync(url);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<ComprehensiveBiDashboardDto>(_biJsonOpts)) ?? new ComprehensiveBiDashboardDto();
        }

        public async Task UpdateBiActionStatusAsync(string actionKey, string status)
        {
            using var res = await _http.PutAsJsonAsync($"manager/bi/actions/{Uri.EscapeDataString(actionKey)}/status", new { Status = status });
            if (!res.IsSuccessStatusCode) throw new InvalidOperationException(await ExtractErrorMessageAsync(res));
        }

        private static string ReadNestedCustomerName(JsonElement item)
        {
            var customerName = ReadString(item, "customerName", "customerFullName", "fullName");
            if (!string.IsNullOrWhiteSpace(customerName))
                return customerName;

            if (TryGetPropertyCI(item, "customer", out var custObj) && custObj.ValueKind == JsonValueKind.Object)
            {
                customerName = ReadString(custObj, "fullName", "customerName", "name");
                if (!string.IsNullOrWhiteSpace(customerName))
                    return customerName;
            }

            if (TryGetPropertyCI(item, "purchase", out var purchObj) && purchObj.ValueKind == JsonValueKind.Object)
            {
                customerName = ReadString(purchObj, "customerName", "customerFullName", "fullName");
                if (!string.IsNullOrWhiteSpace(customerName))
                    return customerName;

                if (TryGetPropertyCI(purchObj, "customer", out var pCust) && pCust.ValueKind == JsonValueKind.Object)
                    return ReadString(pCust, "fullName", "customerName", "name");
            }

            return string.Empty;
        }

        private static JsonElement? ExtractJsonArray(JsonElement root, params string[] wrapperNames)
        {
            if (root.ValueKind == JsonValueKind.Array)
                return root;

            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var name in wrapperNames)
                {
                    if (TryGetPropertyCI(root, name, out var child) && child.ValueKind == JsonValueKind.Array)
                        return child;
                }
            }

            return null;
        }

        private static bool TryGetPropertyCI(JsonElement obj, string name, out JsonElement value)
        {
            if (obj.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in obj.EnumerateObject())
                {
                    if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = prop.Value;
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        private static string ReadString(JsonElement obj, params string[] names)
        {
            foreach (var name in names)
            {
                if (TryGetPropertyCI(obj, name, out var el) && el.ValueKind != JsonValueKind.Null && el.ValueKind != JsonValueKind.Undefined)
                    return el.ValueKind == JsonValueKind.String ? (el.GetString() ?? string.Empty) : el.ToString();
            }

            return string.Empty;
        }

        private static int ReadInt(JsonElement obj, params string[] names)
        {
            foreach (var name in names)
            {
                if (!TryGetPropertyCI(obj, name, out var el)) continue;
                if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n)) return n;
                if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)) return parsed;
            }

            return 0;
        }

        private static decimal ReadDecimal(JsonElement obj, params string[] names)
        {
            foreach (var name in names)
            {
                if (!TryGetPropertyCI(obj, name, out var el)) continue;
                if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)) return d;
                if (el.ValueKind == JsonValueKind.String && decimal.TryParse(el.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed)) return parsed;
            }

            return 0m;
        }

        private static bool ReadBool(JsonElement obj, bool defaultValue, params string[] names)
        {
            foreach (var name in names)
            {
                if (!TryGetPropertyCI(obj, name, out var el)) continue;
                if (el.ValueKind == JsonValueKind.True) return true;
                if (el.ValueKind == JsonValueKind.False) return false;
                if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n)) return n != 0;
                if (el.ValueKind == JsonValueKind.String && bool.TryParse(el.GetString(), out var parsed)) return parsed;
            }

            return defaultValue;
        }

        private static DateTime ReadDateTime(JsonElement obj, params string[] names)
        {
            foreach (var name in names)
            {
                if (!TryGetPropertyCI(obj, name, out var el)) continue;
                if (el.ValueKind == JsonValueKind.String && DateTime.TryParse(el.GetString(), out var dt)) return dt;
            }

            return DateTime.MinValue;
        }
    }

    public class PromotionRowDto
    {
        public int PromotionId { get; set; }
        public string PromotionName { get; set; } = string.Empty;
        public string TargetSegment { get; set; } = string.Empty;
        public string DiscountOffer { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Status { get; set; } = "Active";
        public bool IsActive { get; set; } = true;
        public int TargetedCount { get; set; }
        public decimal ConversionRate { get; set; }
        public string StatusDisplay => Status;
    }

    public class CustomerSimpleDto
    {
        public int CustomerId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int LoyaltyPoints { get; set; }
        public int VisitCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTime? LastPurchaseDate { get; set; }
        public int MonthlyCoffeeCount { get; set; }
        public string QualifyingMonthLabel { get; set; } = string.Empty;
        public bool IsLoyalVip { get; set; }
        public bool IsInactive { get; set; }
        public int DaysSinceLastPurchase { get; set; }
        public string SegmentTag { get; set; } = "Regular";
        public int RewardsReceivedCount { get; set; }
        public string MonthlyCoffeeDisplay => string.IsNullOrWhiteSpace(QualifyingMonthLabel)
            ? $"{MonthlyCoffeeCount} item(s) ({VisitCount} visits)"
            : $"{MonthlyCoffeeCount} item(s) in {QualifyingMonthLabel} ({VisitCount} total)";
        public string LastActivityDisplay => LastPurchaseDate.HasValue
            ? $"{LastPurchaseDate.Value.ToLocalTime():MMM dd, yyyy} ({DaysSinceLastPurchase}d ago)"
            : "No purchases recorded";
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
        public string ComputedStatus { get; set; } = "Active";
        public bool IsUsable { get; set; }
        public int IssuedCount { get; set; }
        public int ConvertedCount { get; set; }
        public decimal ConversionRatePercent { get; set; }

        public string TypeLabel => SourceType == "LoyaltyReward" ? "Loyalty Reward" : "Promotion";
        public string ValidityDisplay => SourceType == "Promotion" && StartDate.HasValue && EndDate.HasValue
            ? $"{StartDate.Value:MMM dd, yyyy} – {EndDate.Value:MMM dd, yyyy}"
            : "Ongoing";
        public string DropdownDisplay => $"[{TypeLabel}] {Name} — {OfferDisplay}";
    }

    public class IssueRewardRequestDto
    {
        public List<int> CustomerIds { get; set; } = new();
        public string SourceType { get; set; } = "Promotion";
        public int ItemId { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class RewardAuditRecordDto
    {
        public int AuditLogId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int RewardId { get; set; }
        public string RewardType { get; set; } = string.Empty;
        public string RewardName { get; set; } = string.Empty;
        public string RewardDisplay { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public DateTime IssuedAt { get; set; }
        public string IssuedBy { get; set; } = string.Empty;
        public string ActorRole { get; set; } = string.Empty;
        public string Status { get; set; } = "Issued";
        public string IssuedAtDisplay => IssuedAt.ToLocalTime().ToString("yyyy-MM-dd hh:mm tt");
    }

    public class IssueRewardResultDto
    {
        public int IssuedCount { get; set; }
        public string RewardName { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public List<RewardAuditRecordDto> Records { get; set; } = new();
    }

    public class LoyaltyRewardRequestDto
    {
        public string RewardName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public int PointsRequired { get; set; } = 100;
        public string RewardValueDisplay { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class ReportKpiDto { public string Title { get; set; } = string.Empty; public string Value { get; set; } = string.Empty; }
    public class ReportFilterOptionsDto { public List<string> Customers { get; set; } = new(); public List<string> RewardsAndPromotions { get; set; } = new(); public List<string> IssuedByUsers { get; set; } = new(); public List<string> ActivityTypes { get; set; } = new(); public List<string> Statuses { get; set; } = new(); }
    public class ReportDetailDto { public string Title { get; set; } = string.Empty; public string Subtitle { get; set; } = string.Empty; public Dictionary<string, string> SummaryFields { get; set; } = new(); public string DetailTableTitle { get; set; } = string.Empty; public List<string> Columns { get; set; } = new(); public List<Dictionary<string, string>> Rows { get; set; } = new(); }

    public class PurchaseReportRowDto { public int PurchaseId { get; set; } public int CustomerId { get; set; } public string CustomerName { get; set; } = string.Empty; public string ProductSummary { get; set; } = string.Empty; public int Quantity { get; set; } public decimal TotalAmount { get; set; } public DateTime PurchaseDate { get; set; } }
    public class PaymentReportRowDto { public int PaymentId { get; set; } public string CustomerName { get; set; } = string.Empty; public string PaymentMethod { get; set; } = string.Empty; public decimal Amount { get; set; } public string Status { get; set; } = "Completed"; public DateTime PaymentDate { get; set; } }
    public class ProductReportRowDto { public int ProductId { get; set; } public string ProductName { get; set; } = string.Empty; public string Category { get; set; } = string.Empty; public decimal Price { get; set; } public int Stock { get; set; } public bool IsAvailable { get; set; } = true; }

    public class ChartPointDto { public string Label { get; set; } = string.Empty; public decimal Value { get; set; } public int SecondaryCount { get; set; } public string DetailSummary { get; set; } = string.Empty; }
    public class BiCustomerDetailDto { public int CustomerId { get; set; } public string CustomerName { get; set; } = string.Empty; public string EmailAddress { get; set; } = string.Empty; public string Segment { get; set; } = string.Empty; public int PurchaseCount { get; set; } public decimal TotalSpent { get; set; } public int LoyaltyPoints { get; set; } public DateTime RegisteredAt { get; set; } public DateTime? LastPurchaseDate { get; set; } public int? DaysSinceLastPurchase { get; set; } public string PreviousActivitySummary { get; set; } = string.Empty; }
    public class BiProductDrilldownDto { public int ProductId { get; set; } public string ProductName { get; set; } = string.Empty; public int TotalQuantity { get; set; } public decimal TotalRevenue { get; set; } public List<BiProductPurchaseRowDto> Purchases { get; set; } = new(); }
    public class BiProductPurchaseRowDto { public int PurchaseId { get; set; } public string CustomerName { get; set; } = string.Empty; public int Quantity { get; set; } public decimal SubTotal { get; set; } public DateTime PurchaseDate { get; set; } }
    public class BiSupportRecordDto { public int CustomerSupportId { get; set; } public string CustomerName { get; set; } = string.Empty; public string Type { get; set; } = string.Empty; public string Message { get; set; } = string.Empty; public string Status { get; set; } = string.Empty; public DateTime CreatedAt { get; set; } }
    public class BiRetentionTrendPointDto { public string MonthLabel { get; set; } = string.Empty; public int RetainedCustomers { get; set; } public int ChurnedCustomers { get; set; } public decimal RetentionRatePercent { get; set; } }
    public class BiRecommendedActionDto { public string ActionKey { get; set; } = string.Empty; public string Title { get; set; } = string.Empty; public string BiFinding { get; set; } = string.Empty; public string RecommendedAction { get; set; } = string.Empty; public string Reason { get; set; } = string.Empty; public string SupportingEvidence { get; set; } = string.Empty; public string ExpectedOutcome { get; set; } = string.Empty; public string Status { get; set; } = "Pending"; public string DrilldownType { get; set; } = string.Empty; }
    public class ComprehensiveBiDashboardDto { public string TenantCode { get; set; } = string.Empty; public int InactivityThresholdDays { get; set; } = 30; public DateTime FromDate { get; set; } public DateTime ToDate { get; set; } public int TotalCustomers { get; set; } public int NewCustomers { get; set; } public int RepeatCustomers { get; set; } public decimal CustomerRetentionRate { get; set; } public int InactiveCustomers { get; set; } public decimal AveragePurchaseFrequency { get; set; } public List<BiCustomerDetailDto> AllCustomerDetails { get; set; } = new(); public List<BiCustomerDetailDto> NewCustomerDetails { get; set; } = new(); public List<BiCustomerDetailDto> RepeatCustomerDetails { get; set; } = new(); public List<BiCustomerDetailDto> RetainedCustomerDetails { get; set; } = new(); public List<BiCustomerDetailDto> InactiveCustomerDetails { get; set; } = new(); public List<BiCustomerDetailDto> NeverPurchasedDetails { get; set; } = new(); public List<ChartPointDto> CustomerGrowthOverTime { get; set; } = new(); public List<ChartPointDto> CustomerSegmentation { get; set; } = new(); public List<ChartPointDto> PurchaseFrequencyDistribution { get; set; } = new(); public List<ChartPointDto> MostPreferredProducts { get; set; } = new(); public List<BiRetentionTrendPointDto> RetentionVsLossTrend { get; set; } = new(); public List<ChartPointDto> SupportAnalysis { get; set; } = new(); public List<BiProductDrilldownDto> ProductDrilldowns { get; set; } = new(); public List<BiSupportRecordDto> SupportRecords { get; set; } = new(); public List<BiRecommendedActionDto> RecommendedActions { get; set; } = new(); }
    public class LoyaltyRewardDto { public int LoyaltyRewardId { get; set; } public string RewardName { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public int PointsRequired { get; set; } public string RewardValueDisplay { get; set; } = string.Empty; public bool IsActive { get; set; } = true; }
    public class RewardRedemptionDto { public int RewardRedemptionId { get; set; } public int CustomerId { get; set; } public string CustomerName { get; set; } = string.Empty; public int LoyaltyRewardId { get; set; } public string RewardName { get; set; } = string.Empty; public int PointsUsed { get; set; } public DateTime RedeemedAt { get; set; } public string RedeemedBy { get; set; } = string.Empty; }
    public class SegmentPromotionRequestDto { public string PromoName { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public string ReasonForCreation { get; set; } = string.Empty; public string SupportingEvidence { get; set; } = string.Empty; public string StrategicObjective { get; set; } = string.Empty; public string SourceKpi { get; set; } = string.Empty; public DateTime? BiAnalysisDate { get; set; } public DateTime? BiFromDate { get; set; } public DateTime? BiToDate { get; set; } public string DiscountDisplay { get; set; } = string.Empty; public decimal DiscountPercent { get; set; } public string TargetSegment { get; set; } = "All"; public DateTime StartDate { get; set; } public DateTime EndDate { get; set; } public bool IsActive { get; set; } = true; public List<int>? SpecificCustomerIds { get; set; } }
    public class SegmentPromotionDto { public int PromotionId { get; set; } public string PromoName { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; public string ReasonForCreation { get; set; } = string.Empty; public string SupportingEvidence { get; set; } = string.Empty; public string StrategicObjective { get; set; } = string.Empty; public string DiscountDisplay { get; set; } = string.Empty; public decimal DiscountPercent { get; set; } public string TargetSegment { get; set; } = "All"; public DateTime StartDate { get; set; } public DateTime EndDate { get; set; } public bool IsActive { get; set; } = true; public string ComputedStatus { get; set; } = "Active"; public int TargetedCustomerCount { get; set; } public int ConvertedPurchaseCount { get; set; } public decimal ConversionRatePercent { get; set; } public string AttributionNote { get; set; } = "Post-assignment purchase timing is not proof of campaign causation."; public List<PromotionParticipantDto> Participants { get; set; } = new(); }
    public class PromotionParticipantDto { public int CustomerId { get; set; } public string CustomerName { get; set; } = string.Empty; public string EmailAddress { get; set; } = string.Empty; public DateTime AssignedAt { get; set; } public bool HasPurchasedAfter { get; set; } public DateTime? ResultingPurchaseDate { get; set; } }
    public class GeneratedReportDto { public string ReportType { get; set; } = string.Empty; public string TenantCode { get; set; } = string.Empty; public DateTime FromDate { get; set; } public DateTime ToDate { get; set; } public string SummaryText { get; set; } = string.Empty; public string HeadlineSummary { get; set; } = string.Empty; public List<ReportKpiDto> Kpis { get; set; } = new(); public List<string> Columns { get; set; } = new(); public List<Dictionary<string, string>> Rows { get; set; } = new(); public List<string> RowKeys { get; set; } = new(); }
}

namespace ManagerUI.Services
{
    public sealed class BiKpiAnalysisClientDto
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
}
