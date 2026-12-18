namespace CRMCoffeeShop.domain.entities;

public class EmailCampaign
{
    public int EmailCampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string TemplateKey { get; set; } = string.Empty;
    public string BodyHtml { get; set; } = string.Empty;
    public int? PromotionId { get; set; }
    public string TargetSegment { get; set; } = "All";
    public string RecipientMode { get; set; } = "Segment";
    public string SelectedCustomerIdsJson { get; set; } = "[]";
    public string Status { get; set; } = "Draft";
    public DateTime? ScheduledAt { get; set; }
    public DateTime? SentAt { get; set; }
    public int TargetedCount { get; set; }
    public int SentCount { get; set; }
    public int DeliveredCount { get; set; }
    public int OpenedCount { get; set; }
    public int ClickedCount { get; set; }
    public int BouncedCount { get; set; }
    public int FailedCount { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}