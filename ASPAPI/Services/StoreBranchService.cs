using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace CRMCoffeeShop.api.Services;

public interface IStoreBranchService
{
    Task<List<StoreBranchDto>> GetAllAsync();
    Task<StoreBranchDto> SaveAsync(StoreBranchSaveRequest request);
}

public sealed class StoreBranchService(ITenantContextProvider tenantProvider) : IStoreBranchService
{
    public async Task<List<StoreBranchDto>> GetAllAsync()
    {
        EnsureAdmin();
        using var db = tenantProvider.CreateActiveDbContext();
        return await db.StoreBranches.AsNoTracking()
            .OrderBy(x => x.BranchCode)
            .Select(x => new StoreBranchDto
            {
                StoreBranchId = x.StoreBranchId,
                BranchCode = x.BranchCode,
                BranchName = x.BranchName,
                Address = x.Address,
                ContactNumber = x.ContactNumber,
                BranchManagerName = x.BranchManagerName,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt
            }).ToListAsync();
    }

    public async Task<StoreBranchDto> SaveAsync(StoreBranchSaveRequest request)
    {
        EnsureAdmin();
        if (string.IsNullOrWhiteSpace(request.BranchName))
            throw new ArgumentException("Branch name is required.");
        if (string.IsNullOrWhiteSpace(request.Address))
            throw new ArgumentException("Branch address is required.");

        using var db = tenantProvider.CreateActiveDbContext();
        StoreBranch entity;
        if (request.StoreBranchId <= 0)
        {
            entity = new StoreBranch
            {
                BranchCode = "TMP-" + Guid.NewGuid().ToString("N")[..12],
                BranchName = request.BranchName.Trim(),
                Address = request.Address.Trim(),
                ContactNumber = (request.ContactNumber ?? string.Empty).Trim(),
                BranchManagerName = (request.BranchManagerName ?? string.Empty).Trim(),
                IsActive = request.IsActive,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                IsSynced = false
            };
            db.StoreBranches.Add(entity);
            await db.SaveChangesAsync();
            entity.BranchCode = $"BR-{entity.StoreBranchId:D4}";
        }
        else
        {
            entity = await db.StoreBranches.FirstOrDefaultAsync(x => x.StoreBranchId == request.StoreBranchId)
                ?? throw new InvalidOperationException("Branch was not found in this tenant.");
            entity.BranchName = request.BranchName.Trim();
            entity.Address = request.Address.Trim();
            entity.ContactNumber = (request.ContactNumber ?? string.Empty).Trim();
            entity.BranchManagerName = (request.BranchManagerName ?? string.Empty).Trim();
            entity.IsActive = request.IsActive;
            entity.UpdatedAt = DateTime.UtcNow;
            entity.IsSynced = false;
        }

        await db.SaveChangesAsync();
        return new StoreBranchDto
        {
            StoreBranchId = entity.StoreBranchId,
            BranchCode = entity.BranchCode,
            BranchName = entity.BranchName,
            Address = entity.Address,
            ContactNumber = entity.ContactNumber,
            BranchManagerName = entity.BranchManagerName,
            IsActive = entity.IsActive,
            CreatedAt = entity.CreatedAt
        };
    }

    private void EnsureAdmin()
    {
        if (!tenantProvider.IsAuthenticated ||
            tenantProvider.CurrentRole is not ("Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Only tenant Admins can manage physical branches.");
    }
}
