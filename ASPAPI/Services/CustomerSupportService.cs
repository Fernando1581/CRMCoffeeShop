using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

public interface ISupportTicketService
{
    Task<List<CustomerSupport>> GetAllAsync(bool includeArchived = false);
    Task<CustomerSupport> CreateAsync(SupportTicketRequest r);
    Task<CustomerSupport?> UpdateAsync(int id, SupportTicketRequest r);
    Task<CustomerSupport?> ResolveAsync(int id);
    Task<bool> ArchiveAsync(int id, string reason);
    Task<bool> RestoreAsync(int id, string reason);
}

public class CustomerSupportService(ITenantContextProvider tenantProvider) : ISupportTicketService
{
    public async Task<List<CustomerSupport>> GetAllAsync(bool includeArchived = false)
    {
        using var db = tenantProvider.CreateActiveDbContext();
        var q = db.CustomerSupports.AsNoTracking();
        q = includeArchived ? q.Where(t => t.IsArchived) : q.Where(t => !t.IsArchived);
        return await q.OrderByDescending(t => t.CreatedAt).ToListAsync();
    }

    public async Task<CustomerSupport> CreateAsync(SupportTicketRequest r)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Unauthorized role for logging support records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var t = new CustomerSupport
        {
            CustomerName = r.CustomerName.Trim(),
            Type = r.Type.Trim(),
            Message = r.Message.Trim(),
            Status = "Pending",
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsSynced = false
        };
        db.CustomerSupports.Add(t);
        await db.SaveChangesAsync();

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "CustomerSupport",
            EntityId = t.CustomerSupportId,
            EntityName = $"{t.Type} - {t.CustomerName}",
            Action = "Created",
            Reason = "Logged customer support entry",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });
        await db.SaveChangesAsync();
        return t;
    }

    public async Task<CustomerSupport?> UpdateAsync(int id, SupportTicketRequest r)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Unauthorized role for editing customer support records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var t = await db.CustomerSupports.FirstOrDefaultAsync(x => x.CustomerSupportId == id && !x.IsArchived);
        if (t is null) return null;

        if (tenantProvider.CurrentRole == "Staff" &&
            string.Equals(t.Status, "Resolved", StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Resolved customer support records are read-only for Staff.");
        }

        string before = $"Customer={t.CustomerName}; Type={t.Type}; Message={t.Message}";

        t.CustomerName = r.CustomerName.Trim();
        t.Type = r.Type.Trim();
        t.Message = r.Message.Trim();
        t.UpdatedAt = DateTime.UtcNow;
        t.IsSynced = false;

        string after = $"Customer={t.CustomerName}; Type={t.Type}; Message={t.Message}";

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "CustomerSupport",
            EntityId = id,
            EntityName = $"{t.Type} - {t.CustomerName}",
            Action = "Updated",
            Reason = "Updated customer support record",
            PreviousValues = before,
            UpdatedValues = after,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });
        await db.SaveChangesAsync();
        return t;
    }

    public async Task<CustomerSupport?> ResolveAsync(int id)
    {
        if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can resolve customer support records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var t = await db.CustomerSupports.FindAsync(id);
        if (t is null) return null;

        t.Status = "Resolved";
        t.ResolvedAt = DateTime.UtcNow;
        t.UpdatedAt = DateTime.UtcNow;
        t.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "CustomerSupport",
            EntityId = id,
            EntityName = $"{t.Type} - {t.CustomerName}",
            Action = "Resolved",
            Reason = "Marked customer support inquiry/complaint as resolved",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });
        await db.SaveChangesAsync();
        return t;
    }

    public async Task<bool> ArchiveAsync(int id, string reason)
    {
        if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can archive support records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var t = await db.CustomerSupports.FindAsync(id);
        if (t is null) return false;

        t.IsArchived = true;
        t.ArchivedAt = DateTime.UtcNow;
        t.ArchiveReason = reason;
        t.ArchivedBy = tenantProvider.CurrentActor;
        t.UpdatedAt = DateTime.UtcNow;
        t.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "CustomerSupport",
            EntityId = id,
            EntityName = $"{t.Type} - {t.CustomerName}",
            Action = "Archived",
            Reason = reason,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RestoreAsync(int id, string reason)
    {
        if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can restore archived support records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var t = await db.CustomerSupports.FindAsync(id);
        if (t is null) return false;

        t.IsArchived = false;
        t.ArchivedAt = null;
        t.ArchiveReason = null;
        t.ArchivedBy = null;
        t.UpdatedAt = DateTime.UtcNow;
        t.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "CustomerSupport",
            EntityId = id,
            EntityName = $"{t.Type} - {t.CustomerName}",
            Action = "Restored",
            Reason = reason,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });
        await db.SaveChangesAsync();
        return true;
    }
}