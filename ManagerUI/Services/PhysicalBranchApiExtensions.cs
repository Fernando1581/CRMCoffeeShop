using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace ManagerUI.Services;

public partial class ApiService
{
    public async Task<List<PhysicalBranchClientDto>> GetPhysicalBranchesAsync()
    {
        using var response = await _http.GetAsync("admin/physical-branches");
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<List<PhysicalBranchClientDto>>(JsonOptions) ?? new();
    }

    public async Task<PhysicalBranchClientDto> SavePhysicalBranchAsync(PhysicalBranchSaveClientRequest request)
    {
        using var response = await _http.PostAsJsonAsync("admin/physical-branches", request);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PhysicalBranchClientDto>(JsonOptions))
            ?? throw new InvalidOperationException("The server returned an empty branch response.");
    }
}

public sealed class PhysicalBranchClientDto
{
    public int StoreBranchId { get; set; }
    public string BranchCode { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string BranchManagerName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public System.DateTime CreatedAt { get; set; }
}

public sealed class PhysicalBranchSaveClientRequest
{
    public int StoreBranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string BranchManagerName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}
