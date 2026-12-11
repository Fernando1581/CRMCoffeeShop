using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

public interface IProductService
{
    Task<List<Product>> GetAllAsync(bool includeArchived = false);
    Task<Product> CreateAsync(ProductRequest r);
    Task<Product?> UpdateAsync(int id, ProductRequest r);
    Task<bool> ArchiveAsync(int id, string reason);
    Task<bool> RestoreAsync(int id, string reason);
}

public class ProductService(ITenantContextProvider tenantProvider) : IProductService
{
    public async Task<List<Product>> GetAllAsync(bool includeArchived = false)
    {
        using var db = tenantProvider.CreateLocalDbContext();
        var query = db.Products.AsNoTracking();
        query = includeArchived ? query.Where(p => p.IsArchived) : query.Where(p => !p.IsArchived);
        return await query.OrderBy(p => p.ProductName).ToListAsync();
    }

    public async Task<Product> CreateAsync(ProductRequest r)
    {
        using var db = tenantProvider.CreateLocalDbContext();
        var code = string.IsNullOrWhiteSpace(r.ProductCode)
            ? $"PRD-{Guid.NewGuid().ToString("N")[..8].ToUpper()}"
            : r.ProductCode.Trim();

        if (await db.Products.AnyAsync(p => p.ProductCode == code))
            throw new InvalidOperationException($"Product code '{code}' already exists.");

        var p = new Product
        {
            ProductCode = code,
            ProductName = r.ProductName.Trim(),
            Category = string.IsNullOrWhiteSpace(r.Category) ? "Beverage" : r.Category.Trim(),
            UnitPrice = r.UnitPrice,
            IsActive = r.IsActive,
            UpdatedAt = DateTime.UtcNow,
            IsSynced = false
        };
        db.Products.Add(p);
        await db.SaveChangesAsync();

        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Product",
            EntityId = p.ProductId,
            EntityName = p.ProductName,
            Action = "Created",
            Reason = "Added new product",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });
        await db.SaveChangesAsync();
        return p;
    }

    public async Task<Product?> UpdateAsync(int id, ProductRequest r)
    {
        using var db = tenantProvider.CreateLocalDbContext();
        var p = await db.Products.FindAsync(id);
        if (p is null) return null;

        p.ProductName = r.ProductName.Trim();
        p.Category = string.IsNullOrWhiteSpace(r.Category) ? p.Category : r.Category.Trim();
        p.UnitPrice = r.UnitPrice;
        p.IsActive = r.IsActive;
        p.UpdatedAt = DateTime.UtcNow;
        p.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Product",
            EntityId = p.ProductId,
            EntityName = p.ProductName,
            Action = "Updated",
            Reason = "Updated product details/price",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });

        await db.SaveChangesAsync();
        return p;
    }

    public async Task<bool> ArchiveAsync(int id, string reason)
    {
        using var db = tenantProvider.CreateLocalDbContext();
        var p = await db.Products.FindAsync(id);
        if (p is null) return false;

        p.IsArchived = true;
        p.IsActive = false;
        p.ArchivedAt = DateTime.UtcNow;
        p.ArchiveReason = reason;
        p.ArchivedBy = tenantProvider.CurrentActor;
        p.UpdatedAt = DateTime.UtcNow;
        p.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Product",
            EntityId = id,
            EntityName = p.ProductName,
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
        if (tenantProvider.CurrentRole == "Staff")
            throw new UnauthorizedAccessException("Staff role cannot restore archived products.");

        using var db = tenantProvider.CreateLocalDbContext();
        var p = await db.Products.FindAsync(id);
        if (p is null) return false;

        p.IsArchived = false;
        p.IsActive = true;
        p.ArchivedAt = null;
        p.ArchiveReason = null;
        p.ArchivedBy = null;
        p.UpdatedAt = DateTime.UtcNow;
        p.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            EntityType = "Product",
            EntityId = id,
            EntityName = p.ProductName,
            Action = "Restored",
            Reason = reason,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole
        });

        await db.SaveChangesAsync();
        return true;
    }
}