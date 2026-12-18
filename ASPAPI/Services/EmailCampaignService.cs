
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CRMCoffeeShop.api.Services;

public interface IEmailCampaignService
{
    Task<List<EmailCampaignDto>> GetCampaignsAsync();

    Task<EmailRecipientPreviewDto> PreviewRecipientsAsync(string segment);

    Task<EmailCampaignDto> CreateCampaignAsync(EmailCampaignRequest request);

    Task<bool> SendCampaignAsync(int campaignId);

    Task<bool> CancelCampaignAsync(int campaignId);

    Task<bool> DeleteCampaignAsync(int campaignId);
}

public class EmailCampaignService : IEmailCampaignService
{
    private readonly ITenantContextProvider _tenantProvider;
    private readonly IConfiguration _config;
    private readonly MasterCrmDBContext _masterDb;

    public EmailCampaignService(
        ITenantContextProvider tenantProvider,
        IConfiguration config,
        MasterCrmDBContext masterDb)
    {
        _tenantProvider = tenantProvider;
        _config = config;
        _masterDb = masterDb;
    }

    public async Task<List<EmailCampaignDto>> GetCampaignsAsync()
    {
        using var db = _tenantProvider.CreateActiveDbContext();

        var campaigns = await db.EmailCampaigns
            .AsNoTracking()
            .OrderByDescending(c => c.EmailCampaignId)
            .ToListAsync();

        return campaigns.Select(ToDto).ToList();
    }

    public async Task<EmailRecipientPreviewDto> PreviewRecipientsAsync(
        string segment)
    {
        if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
        {
            throw new UnauthorizedAccessException(
                "Only Managers or Admins can preview email recipients.");
        }

        var normalizedSegment = string.IsNullOrWhiteSpace(segment)
            ? "All"
            : segment.Trim();

        var allowedSegments = new[]
        {
            "All",
            "New",
            "Regular",
            "High-Value",
            "Inactive",
            "Never Purchased"
        };

        if (!allowedSegments.Contains(
            normalizedSegment,
            StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Unsupported target segment.");
        }

        using var db = _tenantProvider.CreateActiveDbContext();

        var recipients = await ResolveRecipientsAsync(
            db,
            normalizedSegment);

        return new EmailRecipientPreviewDto
        {
            TargetSegment = normalizedSegment,
            EligibleCount = recipients.Count,

            Recipients = recipients
                .Take(100)
                .Select(r => new EmailRecipientPreviewRowDto
                {
                    CustomerId = r.CustomerId,
                    CustomerName = r.Name,
                    EmailAddress = r.Email
                })
                .ToList()
        };
    }

    public async Task<EmailCampaignDto> CreateCampaignAsync(
        EmailCampaignRequest request)
    {
        if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
        {
            throw new UnauthorizedAccessException(
                "Only Managers or Admins can create email campaigns.");
        }

        if (string.IsNullOrWhiteSpace(request.CampaignName) ||
            string.IsNullOrWhiteSpace(request.Subject) ||
            string.IsNullOrWhiteSpace(request.BodyHtml))
        {
            throw new ArgumentException(
                "Campaign name, subject, and email body are required.");
        }

        if (request.ScheduledAt.HasValue &&
            request.ScheduledAt.Value <= DateTime.UtcNow)
        {
            throw new ArgumentException(
                "Scheduled send time must be in the future.");
        }

        var allowedSegments = new[]
        {
            "All",
            "New",
            "Regular",
            "High-Value",
            "Inactive",
            "Never Purchased"
        };

        if (string.IsNullOrWhiteSpace(request.TargetSegment) ||
            !allowedSegments.Contains(
                request.TargetSegment.Trim(),
                StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                "Unsupported email campaign target segment.");
        }

        if (request.PromotionId.HasValue)
        {
            using var checkDb = _tenantProvider.CreateActiveDbContext();

            var promotionExists = await checkDb.Promotions
                .AnyAsync(p =>
                    p.PromotionId == request.PromotionId.Value);

            if (!promotionExists)
            {
                throw new InvalidOperationException(
                    "Selected promotion does not exist.");
            }
        }

        using var db = _tenantProvider.CreateActiveDbContext();

        var campaign = new EmailCampaign
        {
            CampaignName = request.CampaignName.Trim(),
            Subject = request.Subject.Trim(),
            TemplateKey = (request.TemplateKey ?? string.Empty).Trim(),
            BodyHtml = request.BodyHtml,
            PromotionId = request.PromotionId,
            TargetSegment = request.TargetSegment.Trim(),
            ScheduledAt = request.ScheduledAt,

            Status = request.ScheduledAt.HasValue &&
                     request.ScheduledAt.Value > DateTime.UtcNow
                ? "Scheduled"
                : "Draft",

            CreatedBy = _tenantProvider.CurrentActor,
            CreatedAt = DateTime.UtcNow
        };

        db.EmailCampaigns.Add(campaign);

        await db.SaveChangesAsync();

        return ToDto(campaign);
    }

    public async Task<bool> SendCampaignAsync(int campaignId)
    {
        if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
        {
            throw new UnauthorizedAccessException(
                "Only Managers or Admins can send email campaigns.");
        }

        using var db = _tenantProvider.CreateActiveDbContext();

        var campaign = await db.EmailCampaigns
            .FirstOrDefaultAsync(c =>
                c.EmailCampaignId == campaignId);

        if (campaign == null)
        {
            throw new InvalidOperationException("Campaign not found.");
        }

        if (campaign.Status is "Sent" or "Sending")
        {
            throw new InvalidOperationException(
                "Campaign has already been sent or is sending.");
        }

        if (campaign.ScheduledAt.HasValue &&
            campaign.ScheduledAt.Value > DateTime.UtcNow)
        {
            throw new InvalidOperationException(
                "This campaign is scheduled for a future time and cannot be sent early.");
        }

        // Resolve recipients using customer segmentation and consent.
        var recipients = await ResolveRecipientsAsync(
            db,
            campaign.TargetSegment);

        campaign.TargetedCount = recipients.Count;

        if (recipients.Count == 0)
        {
            campaign.Status = "Sent";
            campaign.SentAt = DateTime.UtcNow;

            await db.SaveChangesAsync();

            return true;
        }

        // Read SMTP configuration.
        var smtpHost = _config["Email:SmtpHost"];
        var smtpPortRaw = _config["Email:SmtpPort"];
        var smtpUser = _config["Email:SmtpUser"];
        var smtpPass = _config["Email:SmtpPassword"];
        var fromAddress = _config["Email:FromAddress"];
        var fromName = _config["Email:FromName"] ?? "CRM";

        if (string.IsNullOrWhiteSpace(smtpHost) ||
            !int.TryParse(smtpPortRaw, out int smtpPort) ||
            string.IsNullOrWhiteSpace(fromAddress))
        {
            throw new InvalidOperationException(
                "Email provider is not configured. Set Email:SmtpHost, Email:SmtpPort, Email:FromAddress, Email:SmtpUser, and Email:SmtpPassword.");
        }

        campaign.Status = "Sending";

        await db.SaveChangesAsync();

        int sent = 0;
        int failed = 0;

        using (var client = new SmtpClient(smtpHost, smtpPort))
        {
            client.EnableSsl = true;

            if (!string.IsNullOrWhiteSpace(smtpUser))
            {
                client.Credentials = new NetworkCredential(
                    smtpUser,
                    smtpPass);
            }

            foreach (var recipient in recipients)
            {
                try
                {
                    using var message = new MailMessage
                    {
                        From = new MailAddress(
                            fromAddress,
                            fromName),

                        Subject = campaign.Subject,
                        Body = campaign.BodyHtml,
                        IsBodyHtml = true
                    };

                    message.To.Add(
                        new MailAddress(
                            recipient.Email,
                            recipient.Name));

                    await client.SendMailAsync(message);

                    sent++;
                }
                catch
                {
                    failed++;
                }
            }
        }

        campaign.SentCount = sent;

        // SMTP acceptance does not prove mailbox delivery.
        campaign.DeliveredCount = 0;

        campaign.BouncedCount = failed;

        campaign.Status = sent > 0 ? "Sent" : "Failed";

        campaign.SentAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = _tenantProvider.CurrentTenant,
            EntityType = "EmailCampaign",
            EntityId = campaign.EmailCampaignId,
            EntityName = campaign.CampaignName,
            Action = "Sent",

            Reason =
                $"Sent email campaign '{campaign.CampaignName}' to {sent} recipient(s); {failed} failed.",

            PerformedBy = _tenantProvider.CurrentActor,
            ActorRole = _tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow,
            SyncId = Guid.NewGuid()
        });

        await db.SaveChangesAsync();

        return true;
    }

    public async Task<bool> CancelCampaignAsync(int campaignId)
    {
        if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
        {
            throw new UnauthorizedAccessException(
                "Only Managers or Admins can cancel email campaigns.");
        }

        using var db = _tenantProvider.CreateActiveDbContext();

        var campaign = await db.EmailCampaigns
            .FirstOrDefaultAsync(c =>
                c.EmailCampaignId == campaignId);

        if (campaign == null)
        {
            return false;
        }

        if (campaign.Status == "Sent")
        {
            throw new InvalidOperationException(
                "Cannot cancel a campaign already sent.");
        }

        campaign.Status = "Cancelled";

        await db.SaveChangesAsync();

        return true;
    }

    public async Task<bool> DeleteCampaignAsync(int campaignId)
    {
        if (_tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
        {
            throw new UnauthorizedAccessException(
                "Only Managers or Admins can delete email campaigns.");
        }

        using var db = _tenantProvider.CreateActiveDbContext();

        var campaign = await db.EmailCampaigns
            .FirstOrDefaultAsync(c =>
                c.EmailCampaignId == campaignId);

        if (campaign == null)
        {
            return false;
        }

        if (campaign.Status == "Sent")
        {
            throw new InvalidOperationException(
                "Cannot delete a campaign already sent.");
        }

        db.EmailCampaigns.Remove(campaign);

        await db.SaveChangesAsync();

        return true;
    }

    private async Task<List<(int CustomerId, string Name, string Email)>>
        ResolveRecipientsAsync(
            TenantCrmDbContext db,
            string segment)
    {
        // Only customers who have consented and have not unsubscribed.
        var customers = await db.Customers
            .AsNoTracking()
            .Where(c =>
                !c.IsArchived &&
                c.EmailConsent &&
                c.UnsubscribedAt == null &&
                c.EmailAddress != null &&
                c.EmailAddress != "")
            .ToListAsync();

        if (segment.Equals(
            "All",
            StringComparison.OrdinalIgnoreCase))
        {
            return customers
                .Select(c => (
                    c.CustomerId,
                    c.FullName,
                    c.EmailAddress))
                .ToList();
        }

        // Calculate actual customer purchasing activity.
        var purchasesByCustomer = await db.Purchases
            .AsNoTracking()
            .Where(p => !p.IsArchived)
            .GroupBy(p => p.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                Count = g.Count(),
                Spent = g.Sum(x => x.TotalAmount),
                LastPurchase = g.Max(x => x.PurchaseDate)
            })
            .ToDictionaryAsync(x => x.CustomerId);

        // IMPORTANT:
        // SystemSettings belongs to MasterCrmDBContext,
        // NOT TenantCrmDbContext.
        var setting = await _masterDb.SystemSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(s =>
                s.SettingKey == "InactiveDaysThreshold");

        int inactiveThreshold =
            int.TryParse(setting?.SettingValue, out int days) &&
            days > 0
                ? days
                : 30;

        var now = DateTime.UtcNow;

        var result =
            new List<(int CustomerId, string Name, string Email)>();

        foreach (var customer in customers)
        {
            purchasesByCustomer.TryGetValue(
                customer.CustomerId,
                out var purchase);

            string customerSegment;

            if (purchase == null)
            {
                customerSegment =
                    (now.Date - customer.CreatedAt.Date).TotalDays
                    <= inactiveThreshold
                        ? "New"
                        : "Never Purchased";
            }
            else
            {
                int daysSincePurchase =
                    (int)(now.Date - purchase.LastPurchase.Date)
                    .TotalDays;

                if (daysSincePurchase > inactiveThreshold)
                {
                    customerSegment = "Inactive";
                }
                else if (purchase.Count >= 5 ||
                         purchase.Spent >= 50m)
                {
                    customerSegment = "High-Value";
                }
                else if (purchase.Count >= 2)
                {
                    customerSegment = "Regular";
                }
                else
                {
                    customerSegment = "New";
                }
            }

            if (string.Equals(
                customerSegment,
                segment,
                StringComparison.OrdinalIgnoreCase))
            {
                result.Add((
                    customer.CustomerId,
                    customer.FullName,
                    customer.EmailAddress));
            }
        }

        return result;
    }

    private static EmailCampaignDto ToDto(EmailCampaign campaign)
    {
        return new EmailCampaignDto
        {
            EmailCampaignId = campaign.EmailCampaignId,
            CampaignName = campaign.CampaignName,
            Subject = campaign.Subject,
            TemplateKey = campaign.TemplateKey,
            TargetSegment = campaign.TargetSegment,
            Status = campaign.Status,
            ScheduledAt = campaign.ScheduledAt,
            SentAt = campaign.SentAt,
            TargetedCount = campaign.TargetedCount,
            SentCount = campaign.SentCount,
            DeliveredCount = campaign.DeliveredCount,
            OpenedCount = campaign.OpenedCount,
            ClickedCount = campaign.ClickedCount,
            BouncedCount = campaign.BouncedCount,
            PromotionId = campaign.PromotionId,
            CreatedBy = campaign.CreatedBy,
            CreatedAt = campaign.CreatedAt
        };
    }
}
