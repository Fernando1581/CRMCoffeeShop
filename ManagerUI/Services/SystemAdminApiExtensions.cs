
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace ManagerUI.Services
{
    public partial class ApiService
    {
        public async Task<List<AccountItemClientDto>> GetAccountsListAsync()
        {
            using var resp = await _http.GetAsync("system/accounts");

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return await resp.Content.ReadFromJsonAsync<List<AccountItemClientDto>>(JsonOptions)
                ?? new List<AccountItemClientDto>();
        }

        public async Task<AccountItemClientDto> CreateAccountItemAsync(AccountSaveClientRequest req)
        {
            using var resp = await _http.PostAsJsonAsync("system/accounts", req);

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return (await resp.Content.ReadFromJsonAsync<AccountItemClientDto>(JsonOptions))!;
        }

        public async Task<AccountItemClientDto> UpdateAccountItemAsync(
            int id,
            AccountSaveClientRequest req)
        {
            using var resp = await _http.PutAsJsonAsync($"system/accounts/{id}", req);

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return (await resp.Content.ReadFromJsonAsync<AccountItemClientDto>(JsonOptions))!;
        }

        public async Task<bool> ResetAccountPasswordAsync(
            int accountId,
            string newPassword)
        {
            if (accountId <= 0)
                throw new ArgumentException("Invalid administrator account ID.");

            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
                throw new ArgumentException(
                    "Password must contain at least 6 characters.");

            using var resp = await _http.PostAsJsonAsync(
                $"system/accounts/{accountId}/reset-password",
                new { NewPassword = newPassword }
            );

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return true;
        }

        public async Task DeleteAccountItemAsync(int id)
        {
            using var resp = await _http.DeleteAsync($"system/accounts/{id}");

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));
        }

        public async Task<List<AuditLogClientDto>> GetTenantAuditLogsAsync(int take = 500)
        {
            using var resp = await _http.GetAsync(
                $"admin/audit-logs?take={Math.Clamp(take, 1, 1000)}");

            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException(
                    await ExtractErrorMessageAsync(resp));

            return await resp.Content.ReadFromJsonAsync<List<AuditLogClientDto>>(JsonOptions)
                ?? new List<AuditLogClientDto>();
        }

        public async Task<List<BranchItemClientDto>> GetBranchesListAsync()
        {
            using var resp = await _http.GetAsync("system/branches");

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return await resp.Content.ReadFromJsonAsync<List<BranchItemClientDto>>(JsonOptions)
                ?? new List<BranchItemClientDto>();
        }

        public async Task<BranchItemClientDto> SaveBranchItemAsync(
            BranchItemClientDto branch)
        {
            using var resp = await _http.PostAsJsonAsync("system/branches", branch);

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return (await resp.Content.ReadFromJsonAsync<BranchItemClientDto>(JsonOptions))!;
        }

        public async Task<List<SystemSettingItemClientDto>> GetSystemSettingsListAsync()
        {
            using var resp = await _http.GetAsync("system/settings");

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return await resp.Content.ReadFromJsonAsync<List<SystemSettingItemClientDto>>(JsonOptions)
                ?? new List<SystemSettingItemClientDto>();
        }

        public async Task UpdateSystemSettingItemAsync(int id, string settingValue)
        {
            using var resp = await _http.PutAsJsonAsync(
                $"system/settings/{id}",
                new { SettingValue = settingValue });

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));
        }

        public async Task<string> TriggerCloudSyncAsync(bool runAll = false)
        {
            var endpoint = runAll
                ? "system/sync/run-all"
                : "system/sync/run";

            using var resp = await _http.PostAsync(endpoint, null);

            if (!resp.IsSuccessStatusCode)
                throw new HttpRequestException(
                    await ExtractErrorMessageAsync(resp));

            return "Cloud sync triggered.";
        }
    }

    public class AuditLogClientDto
    {
        public int AuditLogId { get; set; }
        public string EntityType { get; set; } = string.Empty;
        public int EntityId { get; set; }
        public string EntityName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string PerformedBy { get; set; } = string.Empty;
        public string ActorRole { get; set; } = string.Empty;
        public DateTime PerformedAt { get; set; }
    }

    public class AccountItemClientDto
    {
        public int AppUserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string? TenantCode { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class AccountSaveClientRequest
    {
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string? NewPassword { get; set; }
        public string Role { get; set; } = string.Empty;
        public string? TenantCode { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class BranchItemClientDto
    {
        public int CompanyId { get; set; }
        public string CompanyCode { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class SystemSettingItemClientDto
    {
        public int SystemSettingId { get; set; }
        public string SettingKey { get; set; } = string.Empty;
        public string SettingValue { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }
}
