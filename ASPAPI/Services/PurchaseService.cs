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
    Task<List<PurchaseDto>> GetAllAsync(bool includeArchived = false);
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

    public async Task<List<PurchaseDto>> GetAllAsync(bool includeArchived = false)
    {
        using var db = tenantProvider.CreateActiveDbContext();
        var q = Query(db).AsNoTracking();
        q = includeArchived ? q.Where(p => p.IsArchived) : q.Where(p => !p.IsArchived);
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
        var paymentMethod = string.IsNullOrWhiteSpace(r.PaymentMethod) ? "Cash" : r.PaymentMethod.Trim();

        var purchase = new Purchase
        {
            CustomerId = r.CustomerId,
            PurchaseDate = now,
            PaymentMethod = paymentMethod,
            UpdatedAt = now,
            IsSynced = false
        };

        await FillItems(db, purchase, r, previous: null);
        purchase.SubtotalBeforeDiscount = purchase.TotalAmount;
        if (r.PromotionId.HasValue)
        {
            var promo = await db.Promotions.FirstOrDefaultAsync(x => x.PromotionId == r.PromotionId.Value && !x.IsArchived);
            if (promo is null || !promo.IsActive) throw new InvalidOperationException("The selected promotion is unavailable.");
            var customerHasPromotion = await db.PromotionAssignments
                .AnyAsync(a => a.PromotionId == promo.PromotionId && a.CustomerId == customer.CustomerId);
            if (!customerHasPromotion)
                throw new InvalidOperationException("This customer has not been assigned this promotion. The discount cannot be applied.");
            var today = DateTime.UtcNow.AddHours(8).Date;
            if (promo.StartDate.Date > today || promo.EndDate.Date < today) throw new InvalidOperationException("The selected promotion is not currently valid.");
            var customerPurchases = await db.Purchases.AsNoTracking()
                .Where(x => x.CustomerId == customer.CustomerId && !x.IsArchived)
                .Select(x => new { x.PurchaseDate, x.TotalAmount })
                .ToListAsync();
            int purchaseCount = customerPurchases.Count;
            DateTime? lastPurchase = customerPurchases.Count == 0 ? null : customerPurchases.Max(x => x.PurchaseDate).AddHours(8).Date;
            int daysSinceLastPurchase = lastPurchase.HasValue ? (today - lastPurchase.Value).Days : -1;
            decimal customerSpend = customerPurchases.Sum(x => x.TotalAmount);
            if (promo.TargetSegment.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
            {
                if (!lastPurchase.HasValue || daysSinceLastPurchase < 30) throw new InvalidOperationException("This promotion is for customers whose last purchase was at least 30 days ago.");
            }
            else if (promo.TargetSegment.Equals("New", StringComparison.OrdinalIgnoreCase))
            {
                if (purchaseCount > 0 || (today - customer.CreatedAt.AddHours(8).Date).Days > 30) throw new InvalidOperationException("This promotion is for newly registered customers with no purchase history.");
            }
            else if (promo.TargetSegment.Equals("Regular", StringComparison.OrdinalIgnoreCase))
            {
                if (purchaseCount < 2 || daysSinceLastPurchase >= 30) throw new InvalidOperationException("This promotion is for active repeat customers.");
            }
            else if (promo.TargetSegment.Equals("High-Value", StringComparison.OrdinalIgnoreCase))
            {
                var spendTotals = await db.Purchases.AsNoTracking().Where(x => !x.IsArchived)
                    .GroupBy(x => x.CustomerId).Select(g => g.Sum(x => x.TotalAmount)).OrderBy(x => x).ToListAsync();
                if (spendTotals.Count == 0) throw new InvalidOperationException("There is not enough purchase history to verify the High-Value segment.");
                int cutoffIndex = Math.Clamp((int)Math.Ceiling(spendTotals.Count * 0.75m) - 1, 0, spendTotals.Count - 1);
                decimal highValueCutoff = spendTotals[cutoffIndex];
                if (customerSpend < highValueCutoff || daysSinceLastPurchase >= 30) throw new InvalidOperationException("This promotion is for active customers in the top 25% by recorded spending.");
            }
            if (promo.DiscountPercent <= 0 || promo.DiscountPercent > 100) throw new InvalidOperationException("This promotion does not have a valid percentage discount configured.");
            purchase.PromotionId = promo.PromotionId;
            purchase.DiscountAmount = Math.Round(purchase.SubtotalBeforeDiscount * promo.DiscountPercent / 100m, 2);
            purchase.TotalAmount = Math.Max(0m, purchase.SubtotalBeforeDiscount - purchase.DiscountAmount);
        }

        int pointsEarned = (int)Math.Floor(purchase.TotalAmount);
        purchase.PointsEarned = pointsEarned;
        customer.LoyaltyPoints += pointsEarned;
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

        // Mark any active targeted promotions for this customer as converted
        var activeAssignments = await db.PromotionAssignments
            .Include(a => a.Promotion)
            .Where(a => a.CustomerId == purchase.CustomerId
                        && !a.HasPurchasedAfter
                        && a.Promotion != null
                        && a.Promotion.IsActive
                        && !a.Promotion.IsArchived
                        && a.Promotion.StartDate <= now
                        && a.Promotion.EndDate >= now)
            .ToListAsync();

        foreach (var assign in activeAssignments)
        {
            assign.HasPurchasedAfter = true;
            assign.ResultingPurchaseId = purchase.PurchaseId;
            assign.ResultingPurchaseDate = now;
            assign.UpdatedAt = now;
            assign.IsSynced = false;
        }

        await db.SaveChangesAsync();

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Purchase",
            EntityId = purchase.PurchaseId,
            EntityName = $"Purchase #{purchase.PurchaseId} ({customer.FullName})",
            Action = "Created",
            Reason = $"Recorded purchase totaling {purchase.TotalAmount:C2} via {paymentMethod} [{txId}] (+{pointsEarned} pts)",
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

        var oldCustomer = purchase.CustomerId == newCustomer.CustomerId
            ? newCustomer
            : await db.Customers.FindAsync(purchase.CustomerId);

        var previous = purchase.PurchaseItems.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.First());
        decimal oldTotal = purchase.TotalAmount;
        int oldPoints = purchase.PointsEarned;

        db.PurchaseItems.RemoveRange(purchase.PurchaseItems);
        purchase.PurchaseItems.Clear();

        purchase.CustomerId = r.CustomerId;
        purchase.PaymentMethod = string.IsNullOrWhiteSpace(r.PaymentMethod) ? purchase.PaymentMethod : r.PaymentMethod.Trim();

        await FillItems(db, purchase, r, previous);
        purchase.SubtotalBeforeDiscount = purchase.TotalAmount;
        purchase.DiscountAmount = 0m;
        purchase.PromotionId = null;
        if (r.PromotionId.HasValue)
        {
            var promo = await db.Promotions.FirstOrDefaultAsync(x => x.PromotionId == r.PromotionId.Value && !x.IsArchived && x.IsActive);
            var today = DateTime.UtcNow.AddHours(8).Date;
            if (promo is null || promo.StartDate.Date > today || promo.EndDate.Date < today) throw new InvalidOperationException("The selected promotion is unavailable or expired.");
            var customerHasPromotion = await db.PromotionAssignments
                .AnyAsync(a => a.PromotionId == promo.PromotionId && a.CustomerId == newCustomer.CustomerId);
            if (!customerHasPromotion)
                throw new InvalidOperationException("This customer has not been assigned this promotion. The discount cannot be applied.");
            if (promo.DiscountPercent <= 0 || promo.DiscountPercent > 100) throw new InvalidOperationException("This promotion does not have a valid percentage discount configured.");
            purchase.PromotionId = promo.PromotionId;
            purchase.DiscountAmount = Math.Round(purchase.SubtotalBeforeDiscount * promo.DiscountPercent / 100m, 2);
            purchase.TotalAmount = Math.Max(0m, purchase.SubtotalBeforeDiscount - purchase.DiscountAmount);
        }

        int newPoints = (int)Math.Floor(purchase.TotalAmount);
        if (oldCustomer != null && oldCustomer.CustomerId != newCustomer.CustomerId)
        {
            oldCustomer.LoyaltyPoints = Math.Max(0, oldCustomer.LoyaltyPoints - oldPoints);
            oldCustomer.UpdatedAt = DateTime.UtcNow;
            oldCustomer.IsSynced = false;
            newCustomer.LoyaltyPoints += newPoints;
        }
        else
        {
            newCustomer.LoyaltyPoints = Math.Max(0, newCustomer.LoyaltyPoints - oldPoints + newPoints);
        }

        newCustomer.UpdatedAt = DateTime.UtcNow;
        newCustomer.IsSynced = false;

        purchase.PointsEarned = newPoints;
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
            PromotionId = p.PromotionId,
            DiscountAmount = p.DiscountAmount,
            SubtotalBeforeDiscount = p.SubtotalBeforeDiscount,
            CustomerId = p.CustomerId,
            CustomerName = p.Customer?.FullName ?? string.Empty,
            ItemsSummary = string.Join(", ", p.PurchaseItems.Select(i => $"{i.Quantity}x {i.ProductName}")),
            TotalAmount = p.TotalAmount,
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