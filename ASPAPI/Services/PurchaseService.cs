using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

public interface IPurchaseService
{
    Task<List<PurchaseDto>> GetAllAsync(bool includeArchived = false, DateTime? fromDate = null, DateTime? toDate = null);
    Task<PurchaseDto?> GetAsync(int id);
    Task<PurchaseDto> CreateAsync(PurchaseRequest r);
    Task<PurchaseDto?> UpdateAsync(int id, PurchaseRequest r);
    Task<bool> ArchiveAsync(int id, string reason);
    Task<bool> RestoreAsync(int id, string reason);
}

public class PurchaseService(ITenantContextProvider tenantProvider) : IPurchaseService
{
    private static IQueryable<Purchase> Query(TenantCrmDbContext db) =>
        db.Purchases
          .Include(p => p.Customer)
          .Include(p => p.PurchaseItems)
          .Include(p => p.Payments);

    public async Task<List<PurchaseDto>> GetAllAsync(bool includeArchived = false, DateTime? fromDate = null, DateTime? toDate = null)
    {
        using var db = tenantProvider.CreateActiveDbContext();
        var q = Query(db).AsNoTracking();
        q = includeArchived ? q.Where(p => p.IsArchived) : q.Where(p => !p.IsArchived);
        if (fromDate.HasValue) q = q.Where(p => p.PurchaseDate >= fromDate.Value.Date);
        if (toDate.HasValue) q = q.Where(p => p.PurchaseDate < toDate.Value.Date.AddDays(1));
        if (fromDate.HasValue && toDate.HasValue && toDate.Value.Date < fromDate.Value.Date)
            throw new ArgumentException("The purchase end date cannot be earlier than the start date.");
        var list = await q.OrderByDescending(p => p.PurchaseDate).ToListAsync();
        return list.Select(ToDto).ToList();
    }

    public async Task<PurchaseDto?> GetAsync(int id)
    {
        using var db = tenantProvider.CreateActiveDbContext();
        var p = await Query(db).AsNoTracking().FirstOrDefaultAsync(x => x.PurchaseId == id);
        return p is null ? null : ToDto(p);
    }

    public async Task<PurchaseDto> CreateAsync(PurchaseRequest r)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Unauthorized role for recording purchases.");

        using var db = tenantProvider.CreateActiveDbContext();
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == r.CustomerId && !c.IsArchived)
                       ?? throw new InvalidOperationException("Active customer not found.");

        var now = DateTime.UtcNow;
        PromotionAssignment? appliedAssignment = null;
        decimal promotionDiscount = 0m;
        if (r.PromotionId.HasValue)
        {
            var promotion = await db.Promotions.FirstOrDefaultAsync(p =>
                p.PromotionId == r.PromotionId.Value && p.IsActive && !p.IsArchived &&
                p.StartDate <= now.Date && p.EndDate >= now.Date)
                ?? throw new InvalidOperationException("The selected promotion is not active or is outside its validity dates.");
            appliedAssignment = await db.PromotionAssignments
                .FirstOrDefaultAsync(a => a.PromotionId == promotion.PromotionId &&
                    a.CustomerId == customer.CustomerId && !a.HasPurchasedAfter);
            if (appliedAssignment == null)
                throw new InvalidOperationException("This customer has not been assigned the selected promotion, or it has already been redeemed.");
            if (promotion.DiscountPercent <= 0 || promotion.DiscountPercent > 100)
                throw new InvalidOperationException("The selected promotion does not contain a valid percentage discount.");
            promotionDiscount = promotion.DiscountPercent;
        }
        var paymentMethod = string.IsNullOrWhiteSpace(r.PaymentMethod) ? "Cash" : r.PaymentMethod.Trim();

        var purchase = new Purchase
        {
            CustomerId = r.CustomerId,
            PurchaseDate = now,
            PaymentMethod = paymentMethod,
            PromotionId = r.PromotionId,
            UpdatedAt = now,
            IsSynced = false
        };

        await FillItems(db, purchase, r, previous: null);
        if (r.PromotionId.HasValue)
        {
            purchase.PromotionDiscount = Math.Round(purchase.TotalAmount * promotionDiscount / 100m, 2, MidpointRounding.AwayFromZero);
            purchase.TotalAmount = Math.Max(0m, purchase.TotalAmount - purchase.PromotionDiscount);
        }
        purchase.PointsEarned = 0;
        customer.UpdatedAt = now;
        customer.IsSynced = false;

        db.Purchases.Add(purchase);
        await db.SaveChangesAsync();

        // Automatically record the linked Payment entity
        string tenantPrefix = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant).ToUpperInvariant();
        string txId = $"TXN-{tenantPrefix}-{now:yyyyMMdd}-{purchase.PurchaseId:D4}";

        var payment = new Payment
        {
            TransactionId = txId,
            PurchaseId = purchase.PurchaseId,
            CustomerId = purchase.CustomerId,
            AmountPaid = purchase.TotalAmount,
            PaymentMethod = paymentMethod,
            PaymentDate = now,
            Status = "Completed",
            Notes = string.IsNullOrWhiteSpace(r.PaymentNotes) ? null : r.PaymentNotes.Trim(),
            RecordedBy = tenantProvider.CurrentActor,
            UpdatedAt = now,
            IsSynced = false
        };

        db.Payments.Add(payment);

        if (appliedAssignment != null)
        {
            appliedAssignment.HasPurchasedAfter = true;
            appliedAssignment.ResultingPurchaseId = purchase.PurchaseId;
            appliedAssignment.ResultingPurchaseDate = now;
            appliedAssignment.UpdatedAt = now;
            appliedAssignment.IsSynced = false;
        }

        await db.SaveChangesAsync();

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Purchase",
            EntityId = purchase.PurchaseId,
            EntityName = $"Purchase #{purchase.PurchaseId} ({customer.FullName})",
            Action = "Created",
            Reason = $"Recorded purchase totaling {purchase.TotalAmount:C2} via {paymentMethod} [{txId}]" + (purchase.PromotionId.HasValue ? $" using promotion #{purchase.PromotionId} with {purchase.PromotionDiscount:C2} discount." : "."),
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = now
        });

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Payment",
            EntityId = payment.PaymentId,
            EntityName = $"{txId} ({customer.FullName})",
            Action = "Recorded",
            Reason = $"Payment recorded for Purchase #{purchase.PurchaseId}",
            UpdatedValues = $"TxID={txId}; Method={paymentMethod}; Amount={payment.AmountPaid:C2}; Status=Completed",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = now
        });

        await db.SaveChangesAsync();
        return (await GetAsync(purchase.PurchaseId))!;
    }

    public async Task<PurchaseDto?> UpdateAsync(int id, PurchaseRequest r)
    {
        if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can edit purchase records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var purchase = await db.Purchases
            .Include(p => p.PurchaseItems)
            .Include(p => p.Payments)
            .FirstOrDefaultAsync(p => p.PurchaseId == id && !p.IsArchived);

        if (purchase is null) return null;

        var newCustomer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == r.CustomerId && !c.IsArchived)
                          ?? throw new InvalidOperationException("Active customer not found.");

        var previous = purchase.PurchaseItems.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.First());
        decimal oldTotal = purchase.TotalAmount;

        db.PurchaseItems.RemoveRange(purchase.PurchaseItems);
        purchase.PurchaseItems.Clear();

        if (r.PromotionId != purchase.PromotionId)
            throw new InvalidOperationException("A purchase promotion cannot be changed after the transaction has been recorded.");

        purchase.CustomerId = r.CustomerId;
        purchase.PaymentMethod = string.IsNullOrWhiteSpace(r.PaymentMethod) ? purchase.PaymentMethod : r.PaymentMethod.Trim();

        await FillItems(db, purchase, r, previous);
        if (purchase.PromotionId.HasValue)
        {
            var originalPromotion = await db.Promotions.FindAsync(purchase.PromotionId.Value)
                ?? throw new InvalidOperationException("The original promotion record is unavailable; this purchase cannot be recalculated safely.");
            if (originalPromotion.DiscountPercent <= 0 || originalPromotion.DiscountPercent > 100)
                throw new InvalidOperationException("The original promotion has an invalid discount percentage.");
            purchase.PromotionDiscount = Math.Round(purchase.TotalAmount * originalPromotion.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);
            purchase.TotalAmount = Math.Max(0m, purchase.TotalAmount - purchase.PromotionDiscount);
        }
        else
        {
            purchase.PromotionDiscount = 0m;
        }

        newCustomer.UpdatedAt = DateTime.UtcNow;
        newCustomer.IsSynced = false;

        purchase.PointsEarned = 0;
        purchase.UpdatedAt = DateTime.UtcNow;
        purchase.IsSynced = false;

        var linkedPayment = purchase.Payments.OrderByDescending(x => x.PaymentId).FirstOrDefault(x => x.Status != "Voided");
        if (linkedPayment != null)
        {
            string prevPay = $"Customer={linkedPayment.CustomerId}; Method={linkedPayment.PaymentMethod}; Amount={linkedPayment.AmountPaid:C2}";
            linkedPayment.CustomerId = purchase.CustomerId;
            linkedPayment.PaymentMethod = purchase.PaymentMethod;
            linkedPayment.AmountPaid = purchase.TotalAmount;
            if (!string.IsNullOrWhiteSpace(r.PaymentNotes))
                linkedPayment.Notes = r.PaymentNotes.Trim();
            linkedPayment.Status = "Corrected";
            linkedPayment.LastModifiedBy = tenantProvider.CurrentActor;
            linkedPayment.LastModifiedAt = DateTime.UtcNow;
            linkedPayment.LastActionReason = $"Purchase #{id} edited by {tenantProvider.CurrentActor}";
            linkedPayment.UpdatedAt = DateTime.UtcNow;
            linkedPayment.IsSynced = false;

            db.AuditLogs.Add(new AuditLog
            {
                TenantCode = tenantProvider.CurrentTenant,
                EntityType = "Payment",
                EntityId = linkedPayment.PaymentId,
                EntityName = $"{linkedPayment.TransactionId} ({newCustomer.FullName})",
                Action = "Corrected",
                Reason = $"Synchronized with Purchase #{id} edit",
                PreviousValues = prevPay,
                UpdatedValues = $"Customer={linkedPayment.CustomerId}; Method={linkedPayment.PaymentMethod}; Amount={linkedPayment.AmountPaid:C2}",
                PerformedBy = tenantProvider.CurrentActor,
                ActorRole = tenantProvider.CurrentRole,
                PerformedAt = DateTime.UtcNow
            });
        }

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Purchase",
            EntityId = id,
            EntityName = $"Purchase #{id} ({newCustomer.FullName})",
            Action = "Updated",
            Reason = $"Updated amount from {oldTotal:C2} to {purchase.TotalAmount:C2}",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });

        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    public async Task<bool> ArchiveAsync(int id, string reason)
    {
        if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can archive purchase records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var p = await db.Purchases.Include(x => x.Customer).Include(x => x.Payments).FirstOrDefaultAsync(x => x.PurchaseId == id);
        if (p is null) return false;

        p.IsArchived = true;
        p.ArchivedAt = DateTime.UtcNow;
        p.ArchiveReason = reason;
        p.ArchivedBy = tenantProvider.CurrentActor;
        p.UpdatedAt = DateTime.UtcNow;
        p.IsSynced = false;

        foreach (var pay in p.Payments.Where(x => x.Status != "Voided"))
        {
            pay.Status = "Voided";
            pay.LastModifiedBy = tenantProvider.CurrentActor;
            pay.LastModifiedAt = DateTime.UtcNow;
            pay.LastActionReason = $"Purchase #{id} archived: {reason}";
            pay.UpdatedAt = DateTime.UtcNow;
            pay.IsSynced = false;
        }

        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Purchase",
            EntityId = id,
            EntityName = $"Purchase #{id} ({p.Customer?.FullName})",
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
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can restore archived purchases.");

        using var db = tenantProvider.CreateActiveDbContext();
        var p = await db.Purchases.Include(x => x.Customer).Include(x => x.Payments).FirstOrDefaultAsync(x => x.PurchaseId == id);
        if (p is null) return false;

        p.IsArchived = false;
        p.ArchivedAt = null;
        p.ArchiveReason = null;
        p.ArchivedBy = null;
        p.UpdatedAt = DateTime.UtcNow;
        p.IsSynced = false;

        foreach (var pay in p.Payments.Where(x => x.Status == "Voided"))
        {
            pay.Status = "Completed";
            pay.LastModifiedBy = tenantProvider.CurrentActor;
            pay.LastModifiedAt = DateTime.UtcNow;
            pay.LastActionReason = $"Purchase #{id} restored: {reason}";
            pay.UpdatedAt = DateTime.UtcNow;
            pay.IsSynced = false;
        }

        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Purchase",
            EntityId = id,
            EntityName = $"Purchase #{id} ({p.Customer?.FullName})",
            Action = "Restored",
            Reason = reason,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });

        await db.SaveChangesAsync();
        return true;
    }

    private static async Task FillItems(TenantCrmDbContext db, Purchase purchase, PurchaseRequest r, Dictionary<int, PurchaseItem>? previous)
    {
        if (r.PurchaseItems.Count == 0)
            throw new InvalidOperationException("A purchase needs at least one item.");

        var lines = r.PurchaseItems
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        var ids = lines.Select(l => l.ProductId).ToList();
        var products = await db.Products.Where(p => ids.Contains(p.ProductId)).ToDictionaryAsync(p => p.ProductId);

        foreach (var line in lines)
        {
            if (!products.TryGetValue(line.ProductId, out var product))
                throw new InvalidOperationException($"Product {line.ProductId} not found.");

            PurchaseItem? old = null;
            previous?.TryGetValue(line.ProductId, out old);

            if (old is null && (!product.IsActive || product.IsArchived))
                throw new InvalidOperationException($"'{product.ProductName}' is inactive or archived.");

            decimal unitPrice = old is { Quantity: > 0 } ? old.UnitPrice : product.UnitPrice;
            string name = string.IsNullOrWhiteSpace(old?.ProductName) ? product.ProductName : old!.ProductName;

            purchase.PurchaseItems.Add(new PurchaseItem
            {
                ProductId = product.ProductId,
                ProductName = name,
                Quantity = line.Quantity,
                UnitPrice = unitPrice,
                SubTotal = Math.Round(unitPrice * line.Quantity, 2),
                UpdatedAt = DateTime.UtcNow,
                IsSynced = false
            });
        }

        purchase.TotalAmount = purchase.PurchaseItems.Sum(i => i.SubTotal);
    }

    private static PurchaseDto ToDto(Purchase p)
    {
        var latestPayment = p.Payments.OrderByDescending(x => x.PaymentId).FirstOrDefault();
        return new PurchaseDto
        {
            PurchaseId = p.PurchaseId,
            CustomerId = p.CustomerId,
            CustomerName = p.Customer?.FullName ?? string.Empty,
            ItemsSummary = string.Join(", ", p.PurchaseItems.Select(i => $"{i.Quantity}x {i.ProductName}")),
            TotalAmount = p.TotalAmount,
            PromotionId = p.PromotionId,
            PromotionDiscount = p.PromotionDiscount,
            PaymentMethod = latestPayment?.PaymentMethod ?? p.PaymentMethod,
            TransactionId = latestPayment?.TransactionId ?? $"TXN-{p.PurchaseId:D4}",
            PaymentStatus = latestPayment?.Status ?? "Completed",
            PaymentNotes = latestPayment?.Notes,
            PointsEarned = p.PointsEarned,
            PurchaseDate = p.PurchaseDate,
            IsArchived = p.IsArchived,
            ArchiveReason = p.ArchiveReason,
            Items = p.PurchaseItems.Select(i => new PurchaseLineDto
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                SubTotal = i.SubTotal
            }).ToList()
        };
    }
}