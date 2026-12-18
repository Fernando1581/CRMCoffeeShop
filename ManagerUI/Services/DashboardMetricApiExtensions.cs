using System;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace ManagerUI.Services;

public sealed class DashboardMetricAnalysisClientDto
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

public partial class ApiService
{
    public async Task<DashboardMetricAnalysisClientDto> GetDashboardMetricAnalysisAsync(string metric, DateTime from, DateTime to)
    {
        var url = $"manager/bi/analysis?metric={Uri.EscapeDataString(metric)}&fromDate={Uri.EscapeDataString(from.ToString("yyyy-MM-dd"))}&toDate={Uri.EscapeDataString(to.ToString("yyyy-MM-dd"))}";
        using var response = await _http.GetAsync(url);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<DashboardMetricAnalysisClientDto>(JsonOptions) ?? throw new InvalidOperationException("The BI analysis response was empty.");
    }
}
