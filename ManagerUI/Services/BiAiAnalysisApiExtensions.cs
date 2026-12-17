using System.Net.Http.Json;
using System.Text.Json;

namespace ManagerUI.Services;

public partial class ApiService
{
    public async Task<string> AnalyzeDashboardComponentAsync(
        string componentId, string title, string definition, string measures,
        string interpretationGuidance, string businessDecisions, string currentValue,
        string previousValue, string change, string datasetJson, string question,
        List<(string Role, string Content)> history)
    {
        using var dataset = JsonDocument.Parse(string.IsNullOrWhiteSpace(datasetJson) ? "{}" : datasetJson);
        var payload = new
        {
            ComponentId = componentId,
            ComponentTitle = title,
            BusinessDefinition = definition,
            Measures = measures,
            InterpretationGuidance = interpretationGuidance,
            BusinessDecisions = businessDecisions,
            CurrentValue = currentValue,
            PreviousValue = previousValue,
            Change = change,
            Dataset = dataset.RootElement,
            Question = question,
            History = history.Select(x => new { Role = x.Role, Content = x.Content }).ToList()
        };
        using var response = await _http.PostAsJsonAsync("manager/bi/ai-analysis", payload);
        var raw = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            try
            {
                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("message", out var message))
                    throw new InvalidOperationException(message.GetString() ?? raw);
            }
            catch (JsonException) { }
            throw new InvalidOperationException($"AI analysis request failed ({(int)response.StatusCode}): {raw}");
        }
        using var result = JsonDocument.Parse(raw);
        return result.RootElement.GetProperty("analysis").GetString() ?? "No analysis was returned.";
    }
}
