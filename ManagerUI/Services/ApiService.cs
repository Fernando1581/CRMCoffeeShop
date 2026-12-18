using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using CRMCoffeeShop.domain.entities;

namespace ManagerUI.Services
{
    public record LoginSessionDto(
        string Token,
        int UserId,
        string Username,
        string FullName,
        string Role,
        string? TenantCode
    );

    public class PurchaseLineDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal SubTotal { get; set; }
    }

    public class PurchaseDto
    {
        public int PurchaseId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = "Cash";
        public string TransactionId { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = "Completed";
        public string? PaymentNotes { get; set; }
        public string ItemsSummary { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public int? PromotionId { get; set; }
        public decimal PromotionDiscount { get; set; }
        public int PointsEarned { get; set; }
        public DateTime PurchaseDate { get; set; }
        public bool IsArchived { get; set; }
        public string? ArchiveReason { get; set; }
        public List<PurchaseLineDto> Items { get; set; } = new();
    }

    public class PaymentDto
    {
        public int PaymentId { get; set; }
        public string TransactionId { get; set; } = string.Empty;
        public int PurchaseId { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
        public decimal AmountPaid { get; set; }
        public string PaymentMethod { get; set; } = "Cash";
        public DateTime PaymentDate { get; set; }
        public string Status { get; set; } = "Completed";
        public string? Notes { get; set; }
        public string RecordedBy { get; set; } = string.Empty;
        public string? LastModifiedBy { get; set; }
        public DateTime? LastModifiedAt { get; set; }
        public string? LastActionReason { get; set; }
        public string ItemsSummary { get; set; } = string.Empty;
        public decimal PurchaseTotal { get; set; }
    }

    public class CustomerPaymentHistoryDto
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string EmailAddress { get; set; } = string.Empty;
        public decimal TotalAmountPaid { get; set; }
        public int CompletedPaymentCount { get; set; }
        public List<PaymentDto> Payments { get; set; } = new();
    }

    public class SyncStatusDto
    {
        public string TenantCode { get; set; } = string.Empty;
        public bool IsCloudReachable { get; set; }
        public int PendingLocalRecords { get; set; }
        public int SyncedRecordsCount { get; set; }
        public DateTime? LastSyncTime { get; set; }
        public string Message { get; set; } = "Local DB Active (Cloud Backup Ready)";
    }

    public partial class ApiService
    {
        private readonly HttpClient _http;
        private readonly string _token;
        internal static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private const string BaseApiUrl = "https://localhost:7263/";

        public string TenantCode { get; }
        public string Username { get; }
        public string Role { get; }

        public ApiService(string tenantCode, string username = "User", string role = "Staff")
            : this(string.Empty, tenantCode, username, role) { }

        public ApiService(string token, string tenantCode, string username, string role)
        {
            _token = token ?? string.Empty;
            TenantCode = string.IsNullOrWhiteSpace(tenantCode) || tenantCode == "ALL" ? "TenantA" : tenantCode;
            Username = username ?? "User";
            Role = role ?? "Staff";

            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            };

            _http = new HttpClient(handler) { BaseAddress = new Uri(BaseApiUrl) };
            _http.DefaultRequestHeaders.Add("X-Tenant-Code", TenantCode);
            _http.DefaultRequestHeaders.Add("X-Actor-Name", Username);
            _http.DefaultRequestHeaders.Add("X-Actor-Role", Role);

            if (!string.IsNullOrWhiteSpace(_token))
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        }

        public static async Task<(LoginSessionDto? Session, string? Error)> LoginWithDiagnosticsAsync(string username, string password)
        {
            try
            {
                using var handler = new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback = (_, _, _, _) => true
                };
                using var client = new HttpClient(handler)
                {
                    BaseAddress = new Uri(BaseApiUrl),
                    Timeout = TimeSpan.FromSeconds(8)
                };

                var response = await client.PostAsJsonAsync("auth/login", new { Username = username, Password = password });
                if (!response.IsSuccessStatusCode)
                    return (null, await ExtractErrorMessageAsync(response));

                var session = await response.Content.ReadFromJsonAsync<LoginSessionDto>(JsonOptions);
                return (session, null);
            }
            catch (Exception ex)
            {
                return (null, $"Cannot reach API at {BaseApiUrl}. {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        // --- CUSTOMERS ---
        public async Task<List<Customer>> GetCustomersAsync(bool archived = false) =>
            await GetSafeListAsync<Customer>($"manager/customers?archived={archived}");

        public async Task<(bool Success, string? Error)> AddCustomerWithDetailsAsync(Customer customer) =>
            await SendJsonWithDetailsAsync(() => _http.PostAsJsonAsync("staff/customers", new
            {
                customer.FirstName,
                customer.MiddleName,
                customer.LastName,
                customer.EmailAddress
            }));

        public async Task<(bool Success, string? Error)> UpdateCustomerWithDetailsAsync(Customer customer) =>
            await SendJsonWithDetailsAsync(() => _http.PutAsJsonAsync($"manager/customers/{customer.CustomerId}", new
            {
                customer.FirstName,
                customer.MiddleName,
                customer.LastName,
                customer.EmailAddress
            }));

        public async Task<(bool Success, string? Error)> ArchiveCustomerWithDetailsAsync(int id, string reason) =>
            await SendJsonWithDetailsAsync(() => _http.PostAsJsonAsync($"manager/customers/{id}/archive", new { Reason = reason }));

        // --- PRODUCTS ---
        public async Task<List<Product>> GetProductsAsync(bool archived = false) =>
            await GetSafeListAsync<Product>($"manager/products?archived={archived}");

        public async Task<(bool Success, string? Error)> AddProductWithDetailsAsync(Product product)
        {
            var code = string.IsNullOrWhiteSpace(product.ProductCode)
                ? $"{TenantCode}-PRD-{DateTime.UtcNow:HHmmssfff}"
                : product.ProductCode.Trim();

            return await SendJsonWithDetailsAsync(() => _http.PostAsJsonAsync("manager/products", new
            {
                ProductCode = code,
                ProductName = product.ProductName.Trim(),
                Category = string.IsNullOrWhiteSpace(product.Category) ? "Beverage" : product.Category.Trim(),
                product.UnitPrice,
                IsActive = true
            }));
        }

        public async Task<(bool Success, string? Error)> UpdateProductWithDetailsAsync(Product product)
        {
            var code = string.IsNullOrWhiteSpace(product.ProductCode)
                ? $"{TenantCode}-PRD-{product.ProductId:D3}"
                : product.ProductCode.Trim();

            return await SendJsonWithDetailsAsync(() => _http.PutAsJsonAsync($"manager/products/{product.ProductId}", new
            {
                ProductCode = code,
                ProductName = product.ProductName.Trim(),
                Category = string.IsNullOrWhiteSpace(product.Category) ? "Beverage" : product.Category.Trim(),
                product.UnitPrice,
                product.IsActive
            }));
        }

        public async Task<bool> ArchiveProductAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/products/{id}/archive", new { Reason = reason })).IsSuccessStatusCode;

        // --- PURCHASES ---
        public async Task<List<PurchaseDto>> GetPurchasesAsync(bool archived = false, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var query = $"manager/purchases?archived={archived}";
            if (fromDate.HasValue) query += $"&fromDate={Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd"))}";
            if (toDate.HasValue) query += $"&toDate={Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd"))}";
            return await GetSafeListAsync<PurchaseDto>(query);
        }

        public async Task<PurchaseDto?> GetPurchaseByIdAsync(int id)
        {
            try
            {
                var response = await _http.GetAsync($"manager/purchases/{id}");
                return response.IsSuccessStatusCode
                    ? await response.Content.ReadFromJsonAsync<PurchaseDto>(JsonOptions)
                    : null;
            }
            catch
            {
                return null;
            }
        }

        public async Task<(bool Success, string? Error)> AddPurchaseWithDetailsAsync(object payload) =>
            await SendJsonWithDetailsAsync(() => _http.PostAsJsonAsync("staff/purchases", payload));

        public async Task<(bool Success, string? Error)> UpdatePurchaseWithDetailsAsync(object payload, int purchaseId) =>
            await SendJsonWithDetailsAsync(() => _http.PutAsJsonAsync($"manager/purchases/{purchaseId}", payload));

        public async Task<bool> ArchivePurchaseAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/purchases/{id}/archive", new { Reason = reason })).IsSuccessStatusCode;

        // --- PAYMENTS ---
        public async Task<List<PaymentDto>> GetPaymentsAsync(string? search = null, string? paymentMethod = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var queryParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(search))
                queryParts.Add($"search={Uri.EscapeDataString(search.Trim())}");

            var method = paymentMethod?.Trim();
            if (!string.IsNullOrWhiteSpace(method)
                && !method.Equals("All", StringComparison.OrdinalIgnoreCase)
                && !method.Equals("All Methods", StringComparison.OrdinalIgnoreCase)
                && !method.StartsWith("All ", StringComparison.OrdinalIgnoreCase))
            {
                queryParts.Add($"method={Uri.EscapeDataString(method)}");
            }

            if (fromDate.HasValue)
                queryParts.Add($"fromDate={Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd"))}");
            if (toDate.HasValue)
                queryParts.Add($"toDate={Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd"))}");

            var endpoint = queryParts.Count > 0 ? $"manager/payments?{string.Join("&", queryParts)}" : "manager/payments";

            using var response = await _http.GetAsync(endpoint);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"GET {endpoint} failed ({(int)response.StatusCode}): {await ExtractErrorMessageAsync(response)}");

            return await response.Content.ReadFromJsonAsync<List<PaymentDto>>(JsonOptions) ?? new List<PaymentDto>();
        }

        public async Task<CustomerPaymentHistoryDto?> GetCustomerPaymentHistoryAsync(int customerId)
        {
            try
            {
                var response = await _http.GetAsync($"manager/payments/customer/{customerId}");
                return response.IsSuccessStatusCode
                    ? await response.Content.ReadFromJsonAsync<CustomerPaymentHistoryDto>(JsonOptions)
                    : null;
            }
            catch
            {
                return null;
            }
        }

        public async Task<(bool Success, string? Error)> CorrectPaymentWithDetailsAsync(
            int paymentId, string paymentMethod, decimal amountPaid, string? notes, string reason) =>
            await SendJsonWithDetailsAsync(() => _http.PutAsJsonAsync($"manager/payments/{paymentId}/correct", new
            {
                PaymentMethod = paymentMethod,
                AmountPaid = amountPaid,
                Notes = notes,
                Reason = reason
            }));

        public async Task<(bool Success, string? Error)> VoidPaymentWithDetailsAsync(int paymentId, string reason) =>
            await SendJsonWithDetailsAsync(() => _http.PostAsJsonAsync($"manager/payments/{paymentId}/void", new { Reason = reason }));

        // --- CUSTOMER SUPPORT / TICKETS ---
        public async Task<List<CustomerSupport>> GetTicketsAsync(bool archived = false) =>
            await GetSafeListAsync<CustomerSupport>($"manager/customer-support?archived={archived}");

        public async Task<(bool Success, string? Error)> AddSupportWithDetailsAsync(CustomerSupport support) =>
            await SendJsonWithDetailsAsync(() => _http.PostAsJsonAsync("manager/customer-support", new
            {
                CustomerName = support.CustomerName.Trim(),
                Type = string.IsNullOrWhiteSpace(support.Type) ? "Inquiry" : support.Type.Trim(),
                Message = support.Message.Trim()
            }));

        public async Task<(bool Success, string? Error)> UpdateSupportWithDetailsAsync(CustomerSupport support) =>
            await SendJsonWithDetailsAsync(() => _http.PutAsJsonAsync($"manager/customer-support/{support.CustomerSupportId}", new
            {
                CustomerName = support.CustomerName.Trim(),
                Type = string.IsNullOrWhiteSpace(support.Type) ? "Inquiry" : support.Type.Trim(),
                Message = support.Message.Trim()
            }));

        public async Task<(bool Success, string? Error)> ResolveTicketWithDetailsAsync(int id) =>
            await SendJsonWithDetailsAsync(() => _http.PutAsync($"manager/customer-support/{id}/resolve", null));

        public async Task<bool> DeleteTicketAsync(int id) =>
            (await _http.PostAsJsonAsync($"manager/customer-support/{id}/archive", new { Reason = "Removed by manager" })).IsSuccessStatusCode;

        // --- BRANCHES, ROOMS, ACCOUNTS, SETTINGS & SYNC ---
        public async Task<List<Company>> GetBranchesAsync() =>
            await GetSafeListAsync<Company>("system/branches");

        public async Task<bool> SaveBranchAsync(Company branch) =>
            (await _http.PostAsJsonAsync("system/branches", branch)).IsSuccessStatusCode;

        public async Task<List<FunctionRoom>> GetRoomsAsync() =>
            await GetSafeListAsync<FunctionRoom>("admin/rooms");

        public async Task<bool> SaveRoomAsync(FunctionRoom room) =>
            (await _http.PostAsJsonAsync("admin/rooms", room)).IsSuccessStatusCode;

        public async Task<List<AppUser>> GetAccountsAsync() =>
            await GetSafeListAsync<AppUser>("system/accounts");

        public async Task<bool> SaveAccountAsync(AppUser user) =>
            (await _http.PostAsJsonAsync("system/accounts", new
            {
                user.Username,
                user.FullName,
                Password = string.IsNullOrWhiteSpace(user.PasswordHash) ? "Welcome@123" : user.PasswordHash,
                user.Role,
                user.TenantCode
            })).IsSuccessStatusCode;

        public async Task<List<SystemSetting>> GetSettingsAsync() =>
            await GetSafeListAsync<SystemSetting>("system/settings");

        public async Task<bool> SaveSettingAsync(SystemSetting setting) =>
            (await _http.PostAsJsonAsync("system/settings", setting)).IsSuccessStatusCode;

        public async Task<SyncStatusDto> GetSyncStatusAsync()
        {
            try
            {
                var res = await _http.GetAsync("system/sync/status");
                if (res.IsSuccessStatusCode)
                    return await res.Content.ReadFromJsonAsync<SyncStatusDto>(JsonOptions)
                           ?? new SyncStatusDto { IsCloudReachable = false, Message = "Local DB Active (Cloud Backup)" };
            }
            catch { }
            return new SyncStatusDto { IsCloudReachable = false, Message = "Local DB Active (Cloud Backup)" };
        }

        public async Task<SyncStatusDto> RunSyncAsync()
        {
            try
            {
                var res = await _http.PostAsync("system/sync/run", null);
                if (res.IsSuccessStatusCode)
                    return await res.Content.ReadFromJsonAsync<SyncStatusDto>(JsonOptions)
                           ?? new SyncStatusDto { IsCloudReachable = true, Message = "Backup sync to MonsterASP completed." };
            }
            catch (Exception ex)
            {
                return new SyncStatusDto { IsCloudReachable = false, Message = $"Backup sync deferred (working offline): {ex.Message}" };
            }
            return new SyncStatusDto { IsCloudReachable = false, Message = "Cloud backup endpoint offline; local data is safe." };
        }

        private static async Task<(bool Success, string? Error)> SendJsonWithDetailsAsync(Func<Task<HttpResponseMessage>> requestFunc)
        {
            try
            {
                var response = await requestFunc();
                return response.IsSuccessStatusCode
                    ? (true, null)
                    : (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response)
        {
            string raw = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(raw))
                return $"Request failed ({(int)response.StatusCode} {response.ReasonPhrase}).";
            try
            {
                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("message", out var msgProp))
                    return msgProp.GetString() ?? raw;
                if (doc.RootElement.TryGetProperty("title", out var titleProp))
                    return titleProp.GetString() ?? raw;
            }
            catch { }
            return raw;
        }

        private async Task<List<T>> GetSafeListAsync<T>(string endpoint)
        {
            try
            {
                var response = await _http.GetAsync(endpoint);
                if (!response.IsSuccessStatusCode) return new List<T>();
                return await response.Content.ReadFromJsonAsync<List<T>>(JsonOptions) ?? new List<T>();
            }
            catch
            {
                return new List<T>();
            }
        }
    }
}