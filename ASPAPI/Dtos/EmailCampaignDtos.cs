using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMCoffeeShop.api.Dtos;

public class EmailCampaignRequest
{
    [Required, MaxLength(200)]
    public string CampaignName { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    [MaxLength(100)]
    public string TemplateKey { get; set; } = string.Empty;

    [Required, MaxLength(20000)]
    public string BodyHtml { get; set; } = string.Empty;

    public int? PromotionId { get; set; }

    [Required, MaxLength(50)]
    public string TargetSegment { get; set; } = "All";

    [Required, MaxLength(30)]
    public string RecipientMode { get; set; } = "Segment";

    public List<int> SelectedCustomerIds { get; set; } = new();

    public DateTime? ScheduledAt { get; set; }
}

public class EmailCampaignDto
{
    public int EmailCampaignId { get; set; }
    public string CampaignName { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string BodyHtml { get; set; } = string.Empty;
    public string TemplateKey { get; set; } = string.Empty;
    public string TargetSegment { get; set; } = string.Empty;
    public string RecipientMode { get; set; } = "Segment";
    public string Status { get; set; } = string.Empty;
    public DateTime? ScheduledAt { get; set; }
    public DateTime? SentAt { get; set; }
    public int TargetedCount { get; set; }
    public int SentCount { get; set; }
    public int DeliveredCount { get; set; }
    public int OpenedCount { get; set; }
    public int ClickedCount { get; set; }
    public int BouncedCount { get; set; }
    public int FailedCount { get; set; }
    public int? PromotionId { get; set; }
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class EmailRecipientPreviewRequest
{
    public string TargetSegment { get; set; } = "All";
    public string RecipientMode { get; set; } = "Segment";
    public List<int> SelectedCustomerIds { get; set; } = new();
    public int? PromotionId { get; set; }
}

public class EmailRecipientPreviewDto
{
    public string TargetSegment { get; set; } = "All";
    public string RecipientMode { get; set; } = "Segment";
    public int EligibleCount { get; set; }
    public List<EmailRecipientPreviewRowDto> Recipients { get; set; } = new();
}

public class EmailRecipientPreviewRowDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string EmailAddress { get; set; } = string.Empty;
    public string Segment { get; set; } = string.Empty;
}
