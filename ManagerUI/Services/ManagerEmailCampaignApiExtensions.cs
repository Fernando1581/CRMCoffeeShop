using System.Net.Http.Json;
using System.Text.Json;
using CRMCoffeeShop.api.Dtos;

namespace ManagerUI.Services;

public partial class ApiService
{
    private static readonly JsonSerializerOptions EmailJsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<List<EmailCampaignDto>> GetManagerEmailCampaignsAsync()
    {
        using var response = await _http.GetAsync("manager/email-campaigns");
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(await ReadEmailErrorAsync(response));
        return await response.Content.ReadFromJsonAsync<List<EmailCampaignDto>>(EmailJsonOptions) ?? new();
    }

    public async Task<EmailRecipientPreviewDto> PreviewManagerEmailRecipientsAsync(string segment)
    {
        var url = "manager/email-campaigns/recipients/preview?segment=" + Uri.EscapeDataString(segment);
        using var response = await _http.GetAsync(url);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException(await ReadEmailErrorAsync(response));
        return await response.Content.ReadFromJsonAsync<EmailRecipientPreviewDto>(EmailJsonOptions) ?? new();
    }

    public async Task<EmailCampaignDto> CreateManagerEmailCampaignAsync(EmailCampaignRequest request)
    {
        using var response = await _http.PostAsJsonAsync("manager/email-campaigns", request);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ReadEmailErrorAsync(response));
        return await response.Content.ReadFromJsonAsync<EmailCampaignDto>(EmailJsonOptions) ?? new();
    }

    public async Task<EmailCampaignDto> UpdateManagerEmailCampaignAsync(int campaignId, EmailCampaignRequest request)
    {
        using var response = await _http.PutAsJsonAsync($"manager/email-campaigns/{campaignId}", request);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(await ReadEmailErrorAsync(response));
        return await response.Content.ReadFromJsonAsync<EmailCampaignDto>(EmailJsonOptions) ?? new();
    }

    public async Task<List<SegmentPromotionDto>> GetManagerPromotionsForEmailAsync()
    {
        using var response = await _http.GetAsync("manager/retention/promotions");
        if (!response.IsSuccessStatusCode) throw new HttpRequestException(await ReadEmailErrorAsync(response));
        return await response.Content.ReadFromJsonAsync<List<SegmentPromotionDto>>(EmailJsonOptions) ?? new();
    }

    public async Task SendManagerEmailCampaignAsync(int campaignId)
    {
        using var response = await _http.PostAsync($"manager/email-campaigns/{campaignId}/send", null);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ReadEmailErrorAsync(response));
    }

    public async Task CancelManagerEmailCampaignAsync(int campaignId)
    {
        using var response = await _http.PostAsync($"manager/email-campaigns/{campaignId}/cancel", null);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ReadEmailErrorAsync(response));
    }

    public async Task DeleteManagerEmailCampaignAsync(int campaignId)
    {
        using var response = await _http.DeleteAsync($"manager/email-campaigns/{campaignId}");
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await ReadEmailErrorAsync(response));
    }

    private static async Task<string> ReadEmailErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (string.IsNullOrWhiteSpace(body)) return $"Request failed: {(int)response.StatusCode} {response.ReasonPhrase}";
        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("message", out var message))
                return message.GetString() ?? body;
            if (document.RootElement.TryGetProperty("title", out var title))
                return title.GetString() ?? body;
        }
        catch { }
        return body;
    }
}
