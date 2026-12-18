using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

public interface ICustomerService
{
    Task<List<Customer>> GetAllAsync(bool archived = false);
    Task<Customer> CreateAsync(CustomerRequest request);
    Task<Customer?> UpdateAsync(int id, CustomerRequest request);
    Task<bool> ArchiveAsync(int id, string reason);
    Task<bool> RestoreAsync(int id, string reason);
    Task<bool> DeleteCustomerAsync(int id);
}

public class CustomerService(ITenantContextProvider tenantProvider) : ICustomerService
{
    public async Task<List<Customer>> GetAllAsync(bool archived = false)
    {
        using var db = tenantProvider.CreateActiveDbContext();
        return await db.Customers
            .AsNoTracking()
            .Where(c => c.IsArchived == archived)
            .OrderByDescending(c => c.CustomerId)
            .ToListAsync();
    }

    public async Task<Customer> CreateAsync(CustomerRequest request)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Unauthorized role for creating customers.");

        using var db = tenantProvider.CreateActiveDbContext();
        var email = request.EmailAddress.Trim();
        if (await db.Customers.AnyAsync(c => c.EmailAddress == email && !c.IsArchived))
            throw new InvalidOperationException($"A customer with email '{email}' already exists in {tenantProvider.CurrentTenant}.");

        var customer = new Customer
        {
            FirstName = request.FirstName.Trim(),
            MiddleName = request.MiddleName?.Trim() ?? string.Empty,
            LastName = request.LastName.Trim(),
            EmailAddress = email,
            EmailConsent = request.EmailConsent == true,
            LoyaltyPoints = 0,
            IsArchived = false,
            UpdatedAt = DateTime.UtcNow
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Customer",
            EntityId = customer.CustomerId,
            EntityName = customer.FullName,
            Action = "Created",
            Reason = "New customer registered",
            PreviousValues = null,
            UpdatedValues = $"Name={customer.FullName}; Email={customer.EmailAddress}; Points={customer.LoyaltyPoints}",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return customer;
    }

    public async Task<Customer?> UpdateAsync(int id, CustomerRequest request)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Staff, Managers, or Admins can update customer information.");

        using var db = tenantProvider.CreateActiveDbContext();
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id && !c.IsArchived);
        if (customer is null) return null;

        var email = request.EmailAddress.Trim();
        if (await db.Customers.AnyAsync(c => c.CustomerId != id && c.EmailAddress == email && !c.IsArchived))
            throw new InvalidOperationException($"Another active customer already uses email '{email}'.");

        string beforeSnapshot = $"Name={customer.FullName}; Email={customer.EmailAddress}; EmailConsent={customer.EmailConsent}; Points={customer.LoyaltyPoints}";

        bool hadMarketingConsent = customer.EmailConsent == true;
        bool hasMarketingConsent = request.EmailConsent == true;

        customer.FirstName = request.FirstName.Trim();
        customer.MiddleName = request.MiddleName?.Trim() ?? string.Empty;
        customer.LastName = request.LastName.Trim();
        customer.EmailAddress = email;
        customer.EmailConsent = hasMarketingConsent;

        if (hasMarketingConsent)
            customer.UnsubscribedAt = null;
        else if (hadMarketingConsent)
            customer.UnsubscribedAt = DateTime.UtcNow;

        customer.UpdatedAt = DateTime.UtcNow;
        customer.IsSynced = false;

        string afterSnapshot = $"Name={customer.FullName}; Email={customer.EmailAddress}; EmailConsent={customer.EmailConsent}; Points={customer.LoyaltyPoints}";

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Customer",
            EntityId = customer.CustomerId,
            EntityName = customer.FullName,
            Action = "Updated",
            Reason = "Customer details updated",
            PreviousValues = beforeSnapshot,
            UpdatedValues = afterSnapshot,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return customer;
    }

    public async Task<bool> ArchiveAsync(int id, string reason)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Unauthorized role for archiving customer records.");

        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("An audit reason is required to archive a customer.");

        using var db = tenantProvider.CreateActiveDbContext();
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id && !c.IsArchived);
        if (customer is null) return false;

        customer.IsArchived = true;
        customer.ArchivedAt = DateTime.UtcNow;
        customer.ArchiveReason = reason.Trim();
        customer.UpdatedAt = DateTime.UtcNow;
        customer.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Customer",
            EntityId = customer.CustomerId,
            EntityName = customer.FullName,
            Action = "Archived",
            Reason = reason.Trim(),
            PreviousValues = "IsArchived=False",
            UpdatedValues = "IsArchived=True",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> RestoreAsync(int id, string reason)
    {
        if (tenantProvider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Managers or Admins can restore archived customers.");

        using var db = tenantProvider.CreateActiveDbContext();
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.CustomerId == id && c.IsArchived);
        if (customer is null) return false;

        customer.IsArchived = false;
        customer.ArchivedAt = null;
        customer.ArchiveReason = null;
        customer.UpdatedAt = DateTime.UtcNow;
        customer.IsSynced = false;

        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Customer",
            EntityId = customer.CustomerId,
            EntityName = customer.FullName,
            Action = "Restored",
            Reason = string.IsNullOrWhiteSpace(reason) ? "Restored by Manager" : reason.Trim(),
            PreviousValues = "IsArchived=True",
            UpdatedValues = "IsArchived=False",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteCustomerAsync(int id)
    {
        if (tenantProvider.CurrentRole is not ("Staff" or "Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only authorized Staff, Managers, or Admins can delete customer records.");

        using var db = tenantProvider.CreateActiveDbContext();
        var customer = await db.Customers
            .Include(c => c.Purchases)
            .FirstOrDefaultAsync(c => c.CustomerId == id);
        if (customer is null) return false;

        if (customer.Purchases.Any())
            throw new InvalidOperationException(
                $"Cannot delete '{customer.FullName}' because they have {customer.Purchases.Count} linked purchase transaction(s). Archive the customer instead to preserve financial history.");

        string snapshot = $"Name={customer.FullName}; Email={customer.EmailAddress}; Points={customer.LoyaltyPoints}";

        db.Customers.Remove(customer);
        db.AuditLogs.Add(new AuditLog
        {
            TenantCode = tenantProvider.CurrentTenant,
            EntityType = "Customer",
            EntityId = id,
            EntityName = customer.FullName,
            Action = "Deleted",
            Reason = "Deleted customer record with zero purchase dependencies",
            PreviousValues = snapshot,
            UpdatedValues = "[DELETED]",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }
}
