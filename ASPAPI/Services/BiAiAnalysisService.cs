using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace CRMCoffeeShop.api.Services;

public sealed class BiAiAnalysisOptions
{
    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4o-mini";
}

public sealed class BiAiAnalysisRequest
{
    public string ComponentId { get; set; } = string.Empty;
    public string ComponentTitle { get; set; } = string.Empty;
    public string BusinessDefinition { get; set; } = string.Empty;
    public string Measures { get; set; } = string.Empty;
    public string InterpretationGuidance { get; set; } = string.Empty;
    public string BusinessDecisions { get; set; } = string.Empty;
    public string CurrentValue { get; set; } = string.Empty;
    public string PreviousValue { get; set; } = string.Empty;
    public string Change { get; set; } = string.Empty;
    public JsonElement Dataset { get; set; }
    public string Question { get; set; } = string.Empty;
    public List<BiAiChatMessage> History { get; set; } = new();
}

public sealed class BiAiChatMessage
{
    public string Role { get; set; } = "user";
    public string Content { get; set; } = string.Empty;
}

public interface IBiAiAnalysisService
{
    Task<string> AnalyzeAsync(BiAiAnalysisRequest request, CancellationToken cancellationToken = default);
}

public sealed class BiAiAnalysisService : IBiAiAnalysisService
{
    private readonly HttpClient _http;
    private readonly BiAiAnalysisOptions _options;

    public BiAiAnalysisService(HttpClient http, IOptions<BiAiAnalysisOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<string> AnalyzeAsync(BiAiAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException("AI analysis is not configured. Set AiAnalysis:ApiKey (preferably through user-secrets or an environment variable) and AiAnalysis:Model in the ASPAPI configuration.");
        if (string.IsNullOrWhiteSpace(request.ComponentId) || string.IsNullOrWhiteSpace(request.ComponentTitle))
            throw new ArgumentException("A dashboard component identity is required.");

        var systemPrompt = "You are the CRM's business intelligence analyst for a coffee shop manager. Analyze ONLY the supplied CRM data and metadata. Never invent values, causes, benchmarks, records, or comparisons. Distinguish observed facts from hypotheses. If prior-period data is unavailable, say so. Explain what the result means, direction/trends, notable highs/lows or outliers, plausible factors supported by the supplied records, risks, opportunities, and prioritized actionable recommendations. For chart requests, analyze the actual dataset, axes and periods rather than an image. If evidence is insufficient, state exactly what is missing. Keep the response structured with headings: Executive Interpretation, What the Data Shows, Possible Drivers (evidence vs hypothesis), Risks and Opportunities, Priority Actions, Data Limitations. For follow-up questions remain strictly scoped to the selected component and its data. Do not expose customer email addresses or other unnecessary personal data.";

        var context = new
        {
            selectedDashboardComponent = new
            {
                request.ComponentId,
                request.ComponentTitle,
                request.BusinessDefinition,
                request.Measures,
                request.InterpretationGuidance,
                request.BusinessDecisions,
                request.CurrentValue,
                request.PreviousValue,
                request.Change
            },
            actualDashboardDataset = request.Dataset.ValueKind == JsonValueKind.Undefined ? (object)new { } : request.Dataset,
            followUpQuestion = request.Question,
            recentConversation = request.History.TakeLast(8).Select(x => new { x.Role, x.Content })
        };

        var messages = new List<object>
        {
            new { role = "system", content = systemPrompt },
            new { role = "user", content = "Analyze this selected dashboard component using its business metadata and actual underlying CRM data.\n\n" + JsonSerializer.Serialize(context) }
        };
        var payload = new { model = _options.Model, temperature = 0.2, messages };
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(_options.BaseUrl.EndsWith('/') ? _options.BaseUrl : _options.BaseUrl + "/"), "chat/completions"));
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        httpRequest.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await _http.SendAsync(httpRequest, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"AI provider returned {(int)response.StatusCode}: {body[..Math.Min(body.Length, 1200)]}");
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()
            ?? "The AI provider returned an empty analysis.";
    }
}
