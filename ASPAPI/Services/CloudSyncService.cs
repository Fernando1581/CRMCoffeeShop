using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace CRMCoffeeShop.api.Services;

public interface ICloudSyncService
{
    Task<SyncStatusDto> GetSyncStatusAsync(string? tenantOverride = null);
    Task<SyncStatusDto> RunScheduledBackupAsync();
    Task<SyncStatusDto> SyncFullSystemToCloudAsync();
    Task<SyncStatusDto> SyncTenantToCloudAsync(string? tenantOverride = null);
    Task<List<SyncStatusDto>> SyncAllTenantsToCloudAsync();
}

public class CloudSyncService : ICloudSyncService
{
    private readonly MasterCrmDBContext _masterDb;
    private readonly ITenantContextProvider _tenantProvider;
    private readonly IConfiguration _config;
    private static readonly SemaphoreSlim _syncLock = new(1, 1);
    private static DateTime? _lastSyncTime;

    public CloudSyncService(
        MasterCrmDBContext masterDb,
        ITenantContextProvider tenantProvider,
        IConfiguration config)
    {
        _masterDb = masterDb;
        _tenantProvider = tenantProvider;
        _config = config;
    }

    public async Task<SyncStatusDto> GetSyncStatusAsync(string? tenantOverride = null)
    {
        var tenant = ResolveTenantCode(tenantOverride);
        try
        {
            using var localDb = _tenantProvider.CreateLocalSqlDbContext(tenant);
            int localCount = await CountTenantRecordsAsync(localDb);

            using var cloudDb = _tenantProvider.CreateMonsterAspDbContext(tenant);
            bool reachable = await cloudDb.Database.CanConnectAsync();

            if (!reachable)
            {
                return new SyncStatusDto
                {
                    TenantCode = tenant,
                    IsCloudReachable = false,
                    PendingLocalRecords = localCount,
                    SyncedRecordsCount = 0,
                    LastSyncTime = _lastSyncTime,
                    Message = "Local DB Active (MonsterASP Cloud offline)"
                };
            }

            int cloudCount = await CountTenantRecordsAsync(cloudDb);
            int pending = Math.Max(0, localCount - cloudCount);

            return new SyncStatusDto
            {
                TenantCode = tenant,
                IsCloudReachable = true,
                PendingLocalRecords = pending,
                SyncedRecordsCount = cloudCount,
                LastSyncTime = _lastSyncTime,
                Message = pending == 0
                    ? $"Local DB Active • Synced with MonsterASP Cloud ({cloudCount} records)"
                    : $"Local DB Active • {pending} pending record(s) ready for cloud backup"
            };
        }
        catch (Exception ex)
        {
            return new SyncStatusDto
            {
                TenantCode = tenant,
                IsCloudReachable = false,
                LastSyncTime = _lastSyncTime,
                Message = $"Local DB Active (Cloud status unavailable: {GetDeepMessage(ex)})"
            };
        }
    }

    public async Task<SyncStatusDto> RunScheduledBackupAsync()
    {
        await _syncLock.WaitAsync();
        try
        {
            string masterNote = string.Empty;
            try
            {
                await SyncMasterToCloudAsync();
            }
            catch (Exception ex)
            {
                masterNote = $" (Master skipped: {GetDeepMessage(ex)})";
            }

            var results = await SyncActiveTenantsInternalAsync();
            var reachableCount = results.Count(r => r.IsCloudReachable);
            var totalSynced = results.Sum(r => r.SyncedRecordsCount);
            _lastSyncTime = DateTime.UtcNow;

            return new SyncStatusDto
            {
                TenantCode = "ALL",
                IsCloudReachable = reachableCount > 0,
                PendingLocalRecords = results.Sum(r => r.PendingLocalRecords),
                SyncedRecordsCount = totalSynced,
                LastSyncTime = _lastSyncTime,
                Message = reachableCount == results.Count
                    ? $"Cloud backup active: {reachableCount}/{results.Count} branches backed up ({totalSynced} total records).{masterNote}"
                    : $"Backed up {reachableCount}/{results.Count} branches. Details: {string.Join(" | ", results.Select(r => $"{r.TenantCode}: {r.Message}"))}{masterNote}"
            };
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<SyncStatusDto> SyncFullSystemToCloudAsync()
    {
        if (_tenantProvider.CurrentRole != "Super Admin")
            throw new UnauthorizedAccessException("Access denied: Super Admin role required.");

        return await RunScheduledBackupAsync();
    }

    public async Task<SyncStatusDto> SyncTenantToCloudAsync(string? tenantOverride = null)
    {
        var tenant = ResolveTenantCode(tenantOverride);
        await _syncLock.WaitAsync();
        try
        {
            var result = await SyncTenantInternalAsync(tenant);
            if (result.IsCloudReachable)
                _lastSyncTime = DateTime.UtcNow;
            return result;
        }
        finally
        {
            _syncLock.Release();
        }
    }

    public async Task<List<SyncStatusDto>> SyncAllTenantsToCloudAsync()
    {
        if (_tenantProvider.CurrentRole != "Super Admin")
            throw new UnauthorizedAccessException("Access denied: Super Admin role required.");

        await _syncLock.WaitAsync();
        try
        {
            var results = await SyncActiveTenantsInternalAsync();
            if (results.Any(r => r.IsCloudReachable))
                _lastSyncTime = DateTime.UtcNow;
            return results;
        }
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task<List<SyncStatusDto>> SyncActiveTenantsInternalAsync()
    {
        var tenants = await _masterDb.Companies
            .Where(c => c.IsActive)
            .Select(c => c.CompanyCode)
            .ToListAsync();

        if (tenants.Count == 0)
            tenants = new List<string> { "TenantA", "TenantB", "TenantC" };

        var results = new List<SyncStatusDto>();
        foreach (var tenant in tenants)
        {
            try
            {
                results.Add(await SyncTenantInternalAsync(tenant));
            }
            catch (Exception ex)
            {
                results.Add(new SyncStatusDto
                {
                    TenantCode = tenant,
                    IsCloudReachable = false,
                    Message = $"Sync failed for {tenant}: {GetDeepMessage(ex)}"
                });
            }
        }

        return results;
    }

    private async Task SyncMasterToCloudAsync()
    {
        var cloudMasterConn = _config["CloudBackupConnections:Master"]
                              ?? _config.GetConnectionString("MonsterAsp_Master")
                              ?? _config.GetConnectionString("CloudMasterConnection");

        if (string.IsNullOrWhiteSpace(cloudMasterConn))
            throw new InvalidOperationException("MonsterASP Master connection string is not configured.");

        var options = new DbContextOptionsBuilder<MasterCrmDBContext>()
            .UseSqlServer(cloudMasterConn, sql =>
                sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null))
            .Options;

        using var cloudMaster = new MasterCrmDBContext(options);
        if (!await cloudMaster.Database.CanConnectAsync())
            throw new InvalidOperationException("Cannot connect to MonsterASP Master database.");

        await cloudMaster.Database.EnsureCreatedAsync();

        // Sync Companies / Branches
        var localCompanies = await _masterDb.Set<Company>().AsNoTracking().ToListAsync();
        var cloudCompanies = await cloudMaster.Set<Company>().ToListAsync();
        foreach (var local in localCompanies)
        {
            var existing = cloudCompanies.FirstOrDefault(c =>
                c.CompanyCode.Equals(local.CompanyCode, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                cloudMaster.Set<Company>().Add(new Company
                {
                    CompanyCode = local.CompanyCode,
                    CompanyName = local.CompanyName,
                    IsActive = local.IsActive
                });
            }
            else
            {
                existing.CompanyName = local.CompanyName;
                existing.IsActive = local.IsActive;
            }
        }

        // Sync AppUsers
        var localUsers = await _masterDb.Set<AppUser>().AsNoTracking().ToListAsync();
        var cloudUsers = await cloudMaster.Set<AppUser>().ToListAsync();
        foreach (var local in localUsers)
        {
            var existing = cloudUsers.FirstOrDefault(u =>
                u.Username.Equals(local.Username, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                cloudMaster.Set<AppUser>().Add(new AppUser
                {
                    Username = local.Username,
                    FullName = local.FullName,
                    PasswordHash = local.PasswordHash,
                    Role = local.Role,
                    TenantCode = local.TenantCode,
                    IsActive = local.IsActive
                });
            }
            else
            {
                existing.FullName = local.FullName;
                existing.PasswordHash = local.PasswordHash;
                existing.Role = local.Role;
                existing.TenantCode = local.TenantCode;
                existing.IsActive = local.IsActive;
            }
        }

        // Sync SystemSettings
        var localSettings = await _masterDb.Set<SystemSetting>().AsNoTracking().ToListAsync();
        var cloudSettings = await cloudMaster.Set<SystemSetting>().ToListAsync();
        foreach (var local in localSettings)
        {
            var existing = cloudSettings.FirstOrDefault(s =>
                s.SettingKey.Equals(local.SettingKey, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                cloudMaster.Set<SystemSetting>().Add(new SystemSetting
                {
                    SettingKey = local.SettingKey,
                    SettingValue = local.SettingValue,
                    Description = local.Description
                });
            }
            else
            {
                existing.SettingValue = local.SettingValue;
                existing.Description = local.Description;
            }
        }

        // Sync FunctionRooms
        var localRooms = await _masterDb.Set<FunctionRoom>().AsNoTracking().ToListAsync();
        var cloudRooms = await cloudMaster.Set<FunctionRoom>().ToListAsync();
        foreach (var local in localRooms)
        {
            var existing = cloudRooms.FirstOrDefault(r =>
                r.RoomName.Equals(local.RoomName, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                cloudMaster.Set<FunctionRoom>().Add(new FunctionRoom
                {
                    RoomName = local.RoomName,
                    Capacity = local.Capacity,
                    Status = local.Status
                });
            }
            else
            {
                existing.Capacity = local.Capacity;
                existing.Status = local.Status;
            }
        }

        await cloudMaster.SaveChangesAsync();
    }

    private async Task<SyncStatusDto> SyncTenantInternalAsync(string tenant)
    {
        using var localDb = _tenantProvider.CreateLocalSqlDbContext(tenant);
        using var cloudDb = _tenantProvider.CreateMonsterAspDbContext(tenant);

        if (!await cloudDb.Database.CanConnectAsync())
        {
            return new SyncStatusDto
            {
                TenantCode = tenant,
                IsCloudReachable = false,
                PendingLocalRecords = await CountTenantRecordsAsync(localDb),
                SyncedRecordsCount = 0,
                Message = "MonsterASP cloud database is unreachable."
            };
        }

        await cloudDb.Database.EnsureCreatedAsync();
        int syncedCount = 0;

        // 1. Sync Customers & build ID map
        var localCustomers = await localDb.Set<Customer>().AsNoTracking().ToListAsync();
        var cloudCustomers = await cloudDb.Set<Customer>().ToListAsync();
        var customerIdMap = new Dictionary<int, int>();

        foreach (var local in localCustomers)
        {
            var existing = cloudCustomers.FirstOrDefault(c =>
                !string.IsNullOrWhiteSpace(local.EmailAddress) &&
                c.EmailAddress.Equals(local.EmailAddress, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                existing = new Customer
                {
                    FirstName = local.FirstName,
                    MiddleName = local.MiddleName,
                    LastName = local.LastName,
                    EmailAddress = local.EmailAddress,
                    LoyaltyPoints = local.LoyaltyPoints,
                    IsArchived = local.IsArchived,
                    ArchiveReason = local.ArchiveReason
                };
                cloudDb.Set<Customer>().Add(existing);
                cloudCustomers.Add(existing);
            }
            else
            {
                existing.FirstName = local.FirstName;
                existing.MiddleName = local.MiddleName;
                existing.LastName = local.LastName;
                existing.LoyaltyPoints = local.LoyaltyPoints;
                existing.IsArchived = local.IsArchived;
                existing.ArchiveReason = local.ArchiveReason;
            }
            syncedCount++;
        }
        await cloudDb.SaveChangesAsync();

        foreach (var local in localCustomers)
        {
            var match = cloudCustomers.FirstOrDefault(c =>
                c.EmailAddress.Equals(local.EmailAddress, StringComparison.OrdinalIgnoreCase));
            if (match != null)
                customerIdMap[local.CustomerId] = match.CustomerId;
        }

        // 2. Sync Products & build ID map
        var localProducts = await localDb.Set<Product>().AsNoTracking().ToListAsync();
        var cloudProducts = await cloudDb.Set<Product>().ToListAsync();
        var productIdMap = new Dictionary<int, int>();

        foreach (var local in localProducts)
        {
            var existing = cloudProducts.FirstOrDefault(p =>
                p.ProductCode.Equals(local.ProductCode, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                existing = new Product
                {
                    ProductCode = local.ProductCode,
                    ProductName = local.ProductName,
                    Category = local.Category,
                    UnitPrice = local.UnitPrice,
                    IsActive = local.IsActive,
                    IsArchived = local.IsArchived,
                    ArchiveReason = local.ArchiveReason
                };
                cloudDb.Set<Product>().Add(existing);
                cloudProducts.Add(existing);
            }
            else
            {
                existing.ProductName = local.ProductName;
                existing.Category = local.Category;
                existing.UnitPrice = local.UnitPrice;
                existing.IsActive = local.IsActive;
                existing.IsArchived = local.IsArchived;
                existing.ArchiveReason = local.ArchiveReason;
            }
            syncedCount++;
        }
        await cloudDb.SaveChangesAsync();

        foreach (var local in localProducts)
        {
            var match = cloudProducts.FirstOrDefault(p =>
                p.ProductCode.Equals(local.ProductCode, StringComparison.OrdinalIgnoreCase));
            if (match != null)
                productIdMap[local.ProductId] = match.ProductId;
        }

        // 3. Sync Purchases & build ID map
        var localPurchases = await localDb.Set<Purchase>().AsNoTracking().ToListAsync();
        var cloudPurchases = await cloudDb.Set<Purchase>().ToListAsync();
        var purchaseIdMap = new Dictionary<int, int>();

        foreach (var local in localPurchases)
        {
            if (!customerIdMap.TryGetValue(local.CustomerId, out int mappedCustomerId))
                continue;

            var existing = cloudPurchases.FirstOrDefault(p =>
                p.CustomerId == mappedCustomerId &&
                p.PurchaseDate == local.PurchaseDate &&
                p.TotalAmount == local.TotalAmount &&
                p.PaymentMethod == local.PaymentMethod);

            if (existing == null)
            {
                existing = new Purchase
                {
                    CustomerId = mappedCustomerId,
                    PaymentMethod = local.PaymentMethod,
                    TotalAmount = local.TotalAmount,
                    PointsEarned = local.PointsEarned,
                    PurchaseDate = local.PurchaseDate,
                    IsArchived = local.IsArchived,
                    ArchiveReason = local.ArchiveReason
                };
                cloudDb.Set<Purchase>().Add(existing);
                cloudPurchases.Add(existing);
            }
            else
            {
                existing.CustomerId = mappedCustomerId;
                existing.PaymentMethod = local.PaymentMethod;
                existing.TotalAmount = local.TotalAmount;
                existing.PointsEarned = local.PointsEarned;
                existing.PurchaseDate = local.PurchaseDate;
                existing.IsArchived = local.IsArchived;
                existing.ArchiveReason = local.ArchiveReason;
            }
            syncedCount++;
        }
        await cloudDb.SaveChangesAsync();

        foreach (var local in localPurchases)
        {
            if (!customerIdMap.TryGetValue(local.CustomerId, out int mappedCustomerId))
                continue;

            var match = cloudPurchases.FirstOrDefault(p =>
                p.CustomerId == mappedCustomerId &&
                p.PurchaseDate == local.PurchaseDate &&
                p.TotalAmount == local.TotalAmount &&
                p.PaymentMethod == local.PaymentMethod);
            if (match != null)
                purchaseIdMap[local.PurchaseId] = match.PurchaseId;
        }

        // 4. Sync PurchaseItems
        var localItems = await localDb.Set<PurchaseItem>().AsNoTracking().ToListAsync();
        var cloudItems = await cloudDb.Set<PurchaseItem>().ToListAsync();
        foreach (var local in localItems)
        {
            if (!purchaseIdMap.TryGetValue(local.PurchaseId, out int mappedPurchaseId) ||
                !productIdMap.TryGetValue(local.ProductId, out int mappedProductId))
                continue;

            var existing = cloudItems.FirstOrDefault(i =>
                i.PurchaseId == mappedPurchaseId && i.ProductId == mappedProductId);
            if (existing == null)
            {
                cloudDb.Set<PurchaseItem>().Add(new PurchaseItem
                {
                    PurchaseId = mappedPurchaseId,
                    ProductId = mappedProductId,
                    Quantity = local.Quantity,
                    UnitPrice = local.UnitPrice
                });
            }
            else
            {
                existing.Quantity = local.Quantity;
                existing.UnitPrice = local.UnitPrice;
            }
        }

        // 5. Sync Payments
        var localPayments = await localDb.Set<Payment>().AsNoTracking().ToListAsync();
        var cloudPayments = await cloudDb.Set<Payment>().ToListAsync();
        foreach (var local in localPayments)
        {
            if (!purchaseIdMap.TryGetValue(local.PurchaseId, out int mappedPurchaseId) ||
                !customerIdMap.TryGetValue(local.CustomerId, out int mappedCustomerId))
                continue;

            var existing = cloudPayments.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(local.TransactionId) &&
                p.TransactionId.Equals(local.TransactionId, StringComparison.OrdinalIgnoreCase));

            if (existing == null)
            {
                cloudDb.Set<Payment>().Add(new Payment
                {
                    TransactionId = local.TransactionId,
                    PurchaseId = mappedPurchaseId,
                    CustomerId = mappedCustomerId,
                    AmountPaid = local.AmountPaid,
                    PaymentMethod = local.PaymentMethod,
                    PaymentDate = local.PaymentDate,
                    Status = local.Status,
                    Notes = local.Notes,
                    RecordedBy = local.RecordedBy,
                    LastModifiedBy = local.LastModifiedBy,
                    LastModifiedAt = local.LastModifiedAt,
                    LastActionReason = local.LastActionReason
                });
            }
            else
            {
                existing.AmountPaid = local.AmountPaid;
                existing.PaymentMethod = local.PaymentMethod;
                existing.Status = local.Status;
                existing.Notes = local.Notes;
                existing.LastModifiedBy = local.LastModifiedBy;
                existing.LastModifiedAt = local.LastModifiedAt;
                existing.LastActionReason = local.LastActionReason;
            }
            syncedCount++;
        }

        // 6. Sync CustomerSupport Tickets
        var localTickets = await localDb.Set<CustomerSupport>().AsNoTracking().ToListAsync();
        var cloudTickets = await cloudDb.Set<CustomerSupport>().ToListAsync();
        foreach (var local in localTickets)
        {
            var existing = cloudTickets.FirstOrDefault(t =>
                t.CustomerName == local.CustomerName &&
                t.Type == local.Type &&
                t.Message == local.Message);

            if (existing == null)
            {
                cloudDb.Set<CustomerSupport>().Add(new CustomerSupport
                {
                    CustomerName = local.CustomerName,
                    Type = local.Type,
                    Message = local.Message,
                    Status = local.Status,
                    IsArchived = local.IsArchived,
                    ArchiveReason = local.ArchiveReason
                });
            }
            else
            {
                existing.Status = local.Status;
                existing.IsArchived = local.IsArchived;
                existing.ArchiveReason = local.ArchiveReason;
            }
            syncedCount++;
        }

        await cloudDb.SaveChangesAsync();

        return new SyncStatusDto
        {
            TenantCode = tenant,
            IsCloudReachable = true,
            PendingLocalRecords = 0,
            SyncedRecordsCount = syncedCount,
            LastSyncTime = DateTime.UtcNow,
            Message = $"Synced {syncedCount} records to MonsterASP Cloud."
        };
    }

    private string ResolveTenantCode(string? tenantOverride)
    {
        if (!string.IsNullOrWhiteSpace(tenantOverride) &&
            !tenantOverride.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            return tenantOverride;

        if (!string.IsNullOrWhiteSpace(_tenantProvider.CurrentTenant) &&
            !_tenantProvider.CurrentTenant.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            return _tenantProvider.CurrentTenant;

        return "TenantA";
    }

    private static async Task<int> CountTenantRecordsAsync(TenantCrmDbContext db)
    {
        return await db.Set<Customer>().CountAsync()
             + await db.Set<Product>().CountAsync()
             + await db.Set<Purchase>().CountAsync()
             + await db.Set<Payment>().CountAsync()
             + await db.Set<CustomerSupport>().CountAsync();
    }

    private static string GetDeepMessage(Exception ex)
    {
        var current = ex;
        while (current.InnerException != null)
            current = current.InnerException;
        return current.Message;
    }
}