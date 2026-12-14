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
        // --- ACCOUNTS ---
        public async Task<List<AccountItemClientDto>> GetAccountsListAsync()
        {
            using var resp = await _http.GetAsync("system/accounts");
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<List<AccountItemClientDto>>(JsonOptions) ?? new();
        }

        public async Task<AccountItemClientDto> CreateAccountItemAsync(AccountSaveClientRequest req)
        {
            using var resp = await _http.PostAsJsonAsync("system/accounts", req);
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<AccountItemClientDto>(JsonOptions))!;
        }

        public async Task<AccountItemClientDto> UpdateAccountItemAsync(int id, AccountSaveClientRequest req)
        {
            using var resp = await _http.PutAsJsonAsync($"system/accounts/{id}", req);
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<AccountItemClientDto>(JsonOptions))!;
        }

        public async Task DeleteAccountItemAsync(int id)
        {
            using var resp = await _http.DeleteAsync($"system/accounts/{id}");
            resp.EnsureSuccessStatusCode();
        }

        // --- BRANCHES ---
        public async Task<List<BranchItemClientDto>> GetBranchesListAsync()
        {
            using var resp = await _http.GetAsync("system/branches");
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<List<BranchItemClientDto>>(JsonOptions) ?? new();
        }

        public async Task<BranchItemClientDto> SaveBranchItemAsync(BranchItemClientDto branch)
        {
            using var resp = await _http.PostAsJsonAsync("system/branches", branch);
            resp.EnsureSuccessStatusCode();
            return (await resp.Content.ReadFromJsonAsync<BranchItemClientDto>(JsonOptions))!;
        }

        // --- SYSTEM SETTINGS ---
        public async Task<List<SystemSettingItemClientDto>> GetSystemSettingsListAsync()
        {
            using var resp = await _http.GetAsync("system/settings");
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadFromJsonAsync<List<SystemSettingItemClientDto>>(JsonOptions) ?? new();
        }

        public async Task UpdateSystemSettingItemAsync(int id, string settingValue)
        {
            using var resp = await _http.PutAsJsonAsync($"system/settings/{id}", new { SettingValue = settingValue });
            resp.EnsureSuccessStatusCode();
        }

        // --- SYNC ---
        public async Task<string> TriggerCloudSyncAsync(bool runAll = false)
        {
            var endpoint = runAll ? "system/sync/run-all" : "system/sync/run";
            using var resp = await _http.PostAsync(endpoint, null);
            resp.EnsureSuccessStatusCode();
            return "Cloud sync triggered.";
        }
    }

    // --- SYSTEM DTOs ---
    public class AccountItemClientDto { public int AppUserId { get; set; } public string Username { get; set; } = string.Empty; public string FullName { get; set; } = string.Empty; public string Role { get; set; } = string.Empty; public string? TenantCode { get; set; } public bool IsActive { get; set; } = true; }
    public class AccountSaveClientRequest { public string Username { get; set; } = string.Empty; public string FullName { get; set; } = string.Empty; public string Password { get; set; } = string.Empty; public string? NewPassword { get; set; } public string Role { get; set; } = string.Empty; public string? TenantCode { get; set; } public bool IsActive { get; set; } = true; }
    public class BranchItemClientDto { public int CompanyId { get; set; } public string CompanyCode { get; set; } = string.Empty; public string CompanyName { get; set; } = string.Empty; public bool IsActive { get; set; } = true; }
    public class SystemSettingItemClientDto { public int SystemSettingId { get; set; } public string SettingKey { get; set; } = string.Empty; public string SettingValue { get; set; } = string.Empty; public string Description { get; set; } = string.Empty; }
}