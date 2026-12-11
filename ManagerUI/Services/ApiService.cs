using System;
using System.Collections.Generic;
using System.Linq;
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
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private const string BaseApiUrl = "https://localhost:7263/";

        public string TenantCode { get; }
        public string Username { get; }
        public string Role { get; }

        public ApiService() : this("TenantA", "System", "Manager") { }

        public ApiService(ApiService source)
            : this(source._token, source.TenantCode, source.Username, source.Role) { }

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

        public static async Task<LoginSessionDto?> LoginAsync(string username, string password)
        {
            var (session, _) = await LoginWithDiagnosticsAsync(username, password);
            return session;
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

                var payload = new { Username = username, Password = password };
                var response = await client.PostAsJsonAsync("auth/login", payload);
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

        public async Task<(bool Success, string? Error)> AddCustomerWithDetailsAsync(Customer customer)
        {
            try
            {
                var payload = new
                {
                    customer.FirstName,
                    customer.MiddleName,
                    customer.LastName,
                    customer.EmailAddress
                };
                var response = await _http.PostAsJsonAsync("staff/customers", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> AddCustomerAsync(Customer customer) =>
            (await AddCustomerWithDetailsAsync(customer)).Success;

        public async Task<(bool Success, string? Error)> UpdateCustomerWithDetailsAsync(Customer customer)
        {
            try
            {
                var payload = new
                {
                    customer.FirstName,
                    customer.MiddleName,
                    customer.LastName,
                    customer.EmailAddress
                };
                var response = await _http.PutAsJsonAsync($"manager/customers/{customer.CustomerId}", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> UpdateCustomerAsync(Customer customer) =>
            (await UpdateCustomerWithDetailsAsync(customer)).Success;

        public async Task<(bool Success, string? Error)> ArchiveCustomerWithDetailsAsync(int id, string reason)
        {
            try
            {
                var response = await _http.PostAsJsonAsync($"manager/customers/{id}/archive", new { Reason = reason });
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> ArchiveCustomerAsync(int id, string reason) =>
            (await ArchiveCustomerWithDetailsAsync(id, reason)).Success;

        public async Task<bool> RestoreCustomerAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/customers/{id}/restore", new { Reason = reason })).IsSuccessStatusCode;

        public async Task<(bool Success, string? Error)> DeleteCustomerWithDetailsAsync(int id)
        {
            try
            {
                var response = await _http.DeleteAsync($"staff/customers/{id}");
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // --- PRODUCTS ---
        public async Task<List<Product>> GetProductsAsync(bool archived = false) =>
            await GetSafeListAsync<Product>($"manager/products?archived={archived}");

        public async Task<(bool Success, string? Error)> AddProductWithDetailsAsync(Product product)
        {
            try
            {
                var code = string.IsNullOrWhiteSpace(product.ProductCode)
                    ? $"{TenantCode}-PRD-{DateTime.UtcNow:HHmmssfff}"
                    : product.ProductCode.Trim();

                var payload = new
                {
                    ProductCode = code,
                    ProductName = product.ProductName.Trim(),
                    Category = string.IsNullOrWhiteSpace(product.Category) ? "Beverage" : product.Category.Trim(),
                    product.UnitPrice,
                    IsActive = true
                };
                var response = await _http.PostAsJsonAsync("manager/products", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> AddProductAsync(Product product) =>
            (await AddProductWithDetailsAsync(product)).Success;

        public async Task<(bool Success, string? Error)> UpdateProductWithDetailsAsync(Product product)
        {
            try
            {
                var code = string.IsNullOrWhiteSpace(product.ProductCode)
                    ? $"{TenantCode}-PRD-{product.ProductId:D3}"
                    : product.ProductCode.Trim();

                var payload = new
                {
                    ProductCode = code,
                    ProductName = product.ProductName.Trim(),
                    Category = string.IsNullOrWhiteSpace(product.Category) ? "Beverage" : product.Category.Trim(),
                    product.UnitPrice,
                    product.IsActive
                };
                var response = await _http.PutAsJsonAsync($"manager/products/{product.ProductId}", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> UpdateProductAsync(Product product) =>
            (await UpdateProductWithDetailsAsync(product)).Success;

        public async Task<bool> ArchiveProductAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/products/{id}/archive", new { Reason = reason })).IsSuccessStatusCode;

        public async Task<bool> RestoreProductAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/products/{id}/restore", new { Reason = reason })).IsSuccessStatusCode;

        // --- PURCHASES ---
        public async Task<List<PurchaseDto>> GetPurchasesAsync(bool archived = false) =>
            await GetSafeListAsync<PurchaseDto>($"manager/purchases?archived={archived}");

        public async Task<PurchaseDto?> GetPurchaseByIdAsync(int id)
        {
            try
            {
                var response = await _http.GetAsync($"manager/purchases/{id}");
                if (!response.IsSuccessStatusCode) return null;
                return await response.Content.ReadFromJsonAsync<PurchaseDto>(JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        public async Task<(bool Success, string? Error)> AddPurchaseWithDetailsAsync(object payload)
        {
            try
            {
                var normalized = NormalizePurchasePayload(payload);
                var response = await _http.PostAsJsonAsync("staff/purchases", normalized);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> AddPurchaseAsync(Purchase purchase) =>
            (await AddPurchaseWithDetailsAsync(new
            {
                purchase.CustomerId,
                PaymentMethod = string.IsNullOrWhiteSpace(purchase.PaymentMethod) ? "Cash" : purchase.PaymentMethod,
                PurchaseItems = purchase.PurchaseItems.Select(i => new { i.ProductId, i.Quantity }).ToList()
            })).Success;

        public async Task<bool> AddPurchaseAsync(object payload) =>
            (await AddPurchaseWithDetailsAsync(payload)).Success;

        public async Task<(bool Success, string? Error)> UpdatePurchaseWithDetailsAsync(object payload, int purchaseId)
        {
            try
            {
                var normalized = NormalizePurchasePayload(payload);
                var response = await _http.PutAsJsonAsync($"manager/purchases/{purchaseId}", normalized);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> UpdatePurchaseAsync(Purchase purchase, int purchaseId) =>
            (await UpdatePurchaseWithDetailsAsync(new
            {
                purchase.CustomerId,
                PaymentMethod = string.IsNullOrWhiteSpace(purchase.PaymentMethod) ? "Cash" : purchase.PaymentMethod,
                PurchaseItems = purchase.PurchaseItems.Select(i => new { i.ProductId, i.Quantity }).ToList()
            }, purchaseId)).Success;

        public async Task<bool> UpdatePurchaseAsync(object payload, int purchaseId) =>
            (await UpdatePurchaseWithDetailsAsync(payload, purchaseId)).Success;

        public async Task<bool> ArchivePurchaseAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/purchases/{id}/archive", new { Reason = reason })).IsSuccessStatusCode;

        public async Task<bool> RestorePurchaseAsync(int id, string reason) =>
            (await _http.PostAsJsonAsync($"manager/purchases/{id}/restore", new { Reason = reason })).IsSuccessStatusCode;

        private static object NormalizePurchasePayload(object payload)
        {
            var json = JsonSerializer.Serialize(payload);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            int customerId = 0;
            if (root.TryGetProperty("CustomerId", out var cid) || root.TryGetProperty("customerId", out cid))
                customerId = cid.GetInt32();

            string paymentMethod = "Cash";
            if ((root.TryGetProperty("PaymentMethod", out var pm) || root.TryGetProperty("paymentMethod", out pm))
                && pm.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(pm.GetString()))
            {
                paymentMethod = pm.GetString()!;
            }

            string? paymentNotes = null;
            if ((root.TryGetProperty("PaymentNotes", out var pn) || root.TryGetProperty("paymentNotes", out pn))
                && pn.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(pn.GetString()))
            {
                paymentNotes = pn.GetString()!.Trim();
            }

            var items = new List<object>();
            if (root.TryGetProperty("PurchaseItems", out var itemsElem) ||
                root.TryGetProperty("purchaseItems", out itemsElem) ||
                root.TryGetProperty("Items", out itemsElem) ||
                root.TryGetProperty("items", out itemsElem))
            {
                if (itemsElem.ValueKind == JsonValueKind.Array)
                {
                    foreach (var el in itemsElem.EnumerateArray())
                    {
                        int pid = 0;
                        int qty = 1;
                        if (el.TryGetProperty("ProductId", out var pProp) || el.TryGetProperty("productId", out pProp))
                            pid = pProp.GetInt32();
                        if (el.TryGetProperty("Quantity", out var qProp) || el.TryGetProperty("quantity", out qProp))
                            qty = qProp.GetInt32();
                        if (pid > 0 && qty > 0)
                            items.Add(new { ProductId = pid, Quantity = qty });
                    }
                }
            }

            return new
            {
                CustomerId = customerId,
                PaymentMethod = paymentMethod,
                PaymentNotes = paymentNotes,
                PurchaseItems = items
            };
        }

        // --- PAYMENTS ---
        public async Task<List<PaymentDto>> GetPaymentsAsync(string? search = null, string? paymentMethod = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var queryParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(search))
                queryParts.Add($"search={Uri.EscapeDataString(search.Trim())}");
            if (!string.IsNullOrWhiteSpace(paymentMethod) && !paymentMethod.Equals("All", StringComparison.OrdinalIgnoreCase))
                queryParts.Add($"method={Uri.EscapeDataString(paymentMethod.Trim())}");
            if (fromDate.HasValue)
                queryParts.Add($"fromDate={Uri.EscapeDataString(fromDate.Value.ToString("yyyy-MM-dd"))}");
            if (toDate.HasValue)
                queryParts.Add($"toDate={Uri.EscapeDataString(toDate.Value.ToString("yyyy-MM-dd"))}");

            var endpoint = queryParts.Count > 0
                ? $"manager/payments?{string.Join("&", queryParts)}"
                : "manager/payments";

            return await GetSafeListAsync<PaymentDto>(endpoint);
        }

        public async Task<CustomerPaymentHistoryDto?> GetCustomerPaymentHistoryAsync(int customerId)
        {
            try
            {
                var response = await _http.GetAsync($"manager/payments/customer/{customerId}");
                if (!response.IsSuccessStatusCode) return null;
                return await response.Content.ReadFromJsonAsync<CustomerPaymentHistoryDto>(JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        public async Task<(bool Success, string? Error)> CorrectPaymentWithDetailsAsync(
            int paymentId, string paymentMethod, decimal amountPaid, string? notes, string reason)
        {
            try
            {
                var payload = new
                {
                    PaymentMethod = paymentMethod,
                    AmountPaid = amountPaid,
                    Notes = notes,
                    Reason = reason
                };
                var response = await _http.PutAsJsonAsync($"manager/payments/{paymentId}/correct", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<(bool Success, string? Error)> VoidPaymentWithDetailsAsync(int paymentId, string reason)
        {
            try
            {
                var response = await _http.PostAsJsonAsync($"manager/payments/{paymentId}/void", new { Reason = reason });
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        // --- CUSTOMER SUPPORT / TICKETS ---
        public async Task<List<CustomerSupport>> GetTicketsAsync(bool archived = false) =>
            await GetSafeListAsync<CustomerSupport>($"manager/customer-support?archived={archived}");

        public async Task<List<CustomerSupport>> GetSupportListAsync() =>
            await GetTicketsAsync();

        public async Task<(bool Success, string? Error)> AddSupportWithDetailsAsync(CustomerSupport support)
        {
            try
            {
                var payload = new
                {
                    CustomerName = support.CustomerName.Trim(),
                    Type = string.IsNullOrWhiteSpace(support.Type) ? "Inquiry" : support.Type.Trim(),
                    Message = support.Message.Trim()
                };
                var response = await _http.PostAsJsonAsync("manager/customer-support", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<(bool Success, string? Error)> UpdateSupportWithDetailsAsync(CustomerSupport support)
        {
            try
            {
                var payload = new
                {
                    CustomerName = support.CustomerName.Trim(),
                    Type = string.IsNullOrWhiteSpace(support.Type) ? "Inquiry" : support.Type.Trim(),
                    Message = support.Message.Trim()
                };
                var response = await _http.PutAsJsonAsync($"manager/customer-support/{support.CustomerSupportId}", payload);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> AddInquiryAsync(CustomerSupport support) =>
            (await AddSupportWithDetailsAsync(support)).Success;

        public async Task<bool> AddSupportAsync(CustomerSupport support) =>
            (await AddSupportWithDetailsAsync(support)).Success;

        public async Task<(bool Success, string? Error)> ResolveTicketWithDetailsAsync(int id)
        {
            try
            {
                var response = await _http.PutAsync($"manager/customer-support/{id}/resolve", null);
                if (response.IsSuccessStatusCode) return (true, null);
                return (false, await ExtractErrorMessageAsync(response));
            }
            catch (Exception ex)
            {
                return (false, ex.InnerException?.Message ?? ex.Message);
            }
        }

        public async Task<bool> ResolveTicketAsync(int id) =>
            (await ResolveTicketWithDetailsAsync(id)).Success;

        public async Task<bool> ResolveSupportAsync(int id) =>
            await ResolveTicketAsync(id);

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