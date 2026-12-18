using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace ManagerUI.Services;

public sealed class StoreBranchClientDto
{
    public int StoreBranchId { get; set; }
    public string BranchCode { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string BranchManagerName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
}

public partial class ApiService
{
    public async Task<List<StoreBranchClientDto>> GetStoreBranchesAsync()
    {
        using var response = await _http.GetAsync("admin/store-branches");
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<List<StoreBranchClientDto>>(JsonOptions) ?? new();
    }

    public async Task<StoreBranchClientDto> SaveStoreBranchAsync(StoreBranchClientDto branch)
    {
        using var response = await _http.PostAsJsonAsync("admin/store-branches", branch);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<StoreBranchClientDto>(JsonOptions) ?? throw new InvalidOperationException("The server returned an empty branch response.");
    }

    public async Task SetStoreBranchStatusAsync(int id, bool isActive)
    {
        using var response = await _http.PutAsJsonAsync($"admin/store-branches/{id}/status", new { IsActive = isActive });
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
    }
}
