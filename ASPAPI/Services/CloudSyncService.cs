using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace CRMCoffeeShop.api.Services;

public interface ICloudSyncService
{
    Task<SyncStatusDto> GetSyncStatusAsync(string? tenantOverride = null);
    Task<SyncStatusDto> SyncTenantToCloudAsync(string? tenantOverride = null);
    Task<SyncStatusDto> SyncFullSystemToCloudAsync();
    Task<SyncStatusDto> RunScheduledBackupAsync();
    Task<List<SyncStatusDto>> SyncAllTenantsToCloudAsync();
}

public class CloudSyncService : ICloudSyncService
{
    private static readonly SemaphoreSlim _syncLock = new(1, 1);

    private readonly ITenantContextProvider _tenantProvider;
    private readonly MasterCrmDBContext _masterDb;
    private readonly IConfiguration _configuration;

    public CloudSyncService(
        ITenantContextProvider tenantProvider,
        MasterCrmDBContext masterDb,
        IConfiguration configuration)
    {
        _tenantProvider = tenantProvider;
        _masterDb = masterDb;
        _configuration = configuration;
    }

    public async Task<SyncStatusDto> GetSyncStatusAsync(string? tenantOverride = null)
    {
        EnsureAdminOrAbove();
        var targetTenant = ResolveTargetTenant(tenantOverride);

        await using var localDb = _tenantProvider.CreateLocalSqlDbContext(targetTenant);

        var pendingCount =
            await localDb.Products.CountAsync(x => !x.IsSynced) +
            await localDb.Customers.CountAsync(x => !x.IsSynced) +
            await localDb.Purchases.CountAsync(x => !x.IsSynced) +
            await localDb.Payments.CountAsync(x => !x.IsSynced) +
            await localDb.CustomerSupports.CountAsync(x => !x.IsSynced) +
            await localDb.AuditLogs.CountAsync(x => !x.IsSynced);

        var syncedCount =
            await localDb.Products.CountAsync(x => x.IsSynced) +
            await localDb.Customers.CountAsync(x => x.IsSynced) +
            await localDb.Purchases.CountAsync(x => x.IsSynced) +
            await localDb.Payments.CountAsync(x => x.IsSynced) +
            await localDb.CustomerSupports.CountAsync(x => x.IsSynced) +
            await localDb.AuditLogs.CountAsync(x => x.IsSynced);

        var status = new SyncStatusDto
        {
            TenantCode = targetTenant,
            PendingLocalRecords = pendingCount,
            SyncedRecordsCount = syncedCount
        };

        try
        {
            await using var cloudDb = _tenantProvider.CreateMonsterAspDbContext(targetTenant);
            status.IsCloudReachable = await cloudDb.Database.CanConnectAsync();
            status.Message = status.IsCloudReachable
                ? $"MonsterASP Cloud ({targetTenant}) is online. Local records: {syncedCount + pendingCount} ({pendingCount} pending)."
                : $"MonsterASP Cloud ({targetTenant}) is unreachable. Check CloudBackupConnections:{targetTenant} in appsettings.json.";
        }
        catch (Exception ex)
        {
            status.IsCloudReachable = false;
            status.Message = $"Cloud connection error: {GetDeepMessage(ex)}";
        }

        return status;
    }

    public async Task<SyncStatusDto> SyncFullSystemToCloudAsync()
    {
        EnsureAdminOrAbove();
        return await RunScheduledBackupAsync();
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
                        Message = GetDeepMessage(ex)
                    });
                }
            }

            var reachableCount = results.Count(r => r.IsCloudReachable);
            var totalSynced = results.Sum(r => r.SyncedRecordsCount);

            return new SyncStatusDto
            {
                TenantCode = "ALL",
                IsCloudReachable = reachableCount > 0,
                PendingLocalRecords = results.Sum(r => r.PendingLocalRecords),
                SyncedRecordsCount = totalSynced,
                LastSyncTime = DateTime.UtcNow,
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

    public async Task SyncMasterToCloudAsync()
    {
        var cloudMasterConn = _configuration["CloudBackupConnections:MasterConnection"]
                              ?? _configuration.GetConnectionString("MonsterAsp_Master");
        if (string.IsNullOrWhiteSpace(cloudMasterConn))
            return;

        var options = new DbContextOptionsBuilder<MasterCrmDBContext>()
            .UseSqlServer(cloudMasterConn)
            .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
            .Options;

        await using var cloudMasterDb = new MasterCrmDBContext(options);
        if (!await cloudMasterDb.Database.CanConnectAsync())
            throw new InvalidOperationException("Cannot connect to CloudBackupConnections:MasterConnection.");

        await cloudMasterDb.Database.EnsureCreatedAsync();

        foreach (var company in await _masterDb.Companies.AsNoTracking().ToListAsync())
        {
            var existing = await cloudMasterDb.Companies.FirstOrDefaultAsync(c => c.CompanyCode == company.CompanyCode);
            if (existing is null)
            {
                cloudMasterDb.Companies.Add(new Company
                {
                    CompanyCode = company.CompanyCode,
                    CompanyName = company.CompanyName,
                    IsActive = company.IsActive
                });
            }
            else
            {
                existing.CompanyName = company.CompanyName;
                existing.IsActive = company.IsActive;
            }
        }

        foreach (var user in await _masterDb.AppUsers.AsNoTracking().ToListAsync())
        {
            var existing = await cloudMasterDb.AppUsers.FirstOrDefaultAsync(u => u.Username == user.Username);
            if (existing is null)
            {
                cloudMasterDb.AppUsers.Add(new AppUser
                {
                    Username = user.Username,
                    PasswordHash = user.PasswordHash,
                    FullName = user.FullName,
                    Role = user.Role,
                    TenantCode = user.TenantCode,
                    IsActive = user.IsActive
                });
            }
            else
            {
                existing.PasswordHash = user.PasswordHash;
                existing.FullName = user.FullName;
                existing.Role = user.Role;
                existing.TenantCode = user.TenantCode;
                existing.IsActive = user.IsActive;
            }
        }

        foreach (var setting in await _masterDb.SystemSettings.AsNoTracking().ToListAsync())
        {
            var existing = await cloudMasterDb.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == setting.SettingKey);
            if (existing is null)
            {
                cloudMasterDb.SystemSettings.Add(new SystemSetting
                {
                    SettingKey = setting.SettingKey,
                    SettingValue = setting.SettingValue,
                    Description = setting.Description,
                    UpdatedAt = DateTime.UtcNow
                });
            }
            else
            {
                existing.SettingValue = setting.SettingValue;
                existing.Description = setting.Description;
                existing.UpdatedAt = DateTime.UtcNow;
            }
        }

        await cloudMasterDb.SaveChangesAsync();
    }

    public async Task<SyncStatusDto> SyncTenantToCloudAsync(string? tenantOverride = null)
    {
        EnsureAdminOrAbove();
        var targetTenant = ResolveTargetTenant(tenantOverride);

        await _syncLock.WaitAsync();
        try
        {
            return await SyncTenantInternalAsync(targetTenant);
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
        finally
        {
            _syncLock.Release();
        }
    }

    private async Task<SyncStatusDto> SyncTenantInternalAsync(string targetTenant)
    {
        await using var localDb = _tenantProvider.CreateLocalSqlDbContext(targetTenant);
        await using var cloudDb = _tenantProvider.CreateMonsterAspDbContext(targetTenant);

        if (!await cloudDb.Database.CanConnectAsync())
        {
            return new SyncStatusDto
            {
                TenantCode = targetTenant,
                IsCloudReachable = false,
                Message = $"Cannot connect to CloudBackupConnections:{targetTenant}."
            };
        }

        await cloudDb.Database.EnsureCreatedAsync();
        await BackfillMissingSyncIdsAsync(localDb);

        var productIdMap = await SyncProductsAsync(localDb, cloudDb);
        var customerIdMap = await SyncCustomersAsync(localDb, cloudDb);
        await SyncFunctionRoomsAsync(localDb, cloudDb);

        var purchaseIdMap = await SyncPurchasesAsync(localDb, cloudDb, customerIdMap, productIdMap);

        await SyncPaymentsAsync(localDb, cloudDb, purchaseIdMap, customerIdMap);
        await SyncSupportTicketsAsync(localDb, cloudDb);
        await SyncAuditLogsAsync(localDb, cloudDb);

        await MarkAllLocalSyncedAsync(localDb);

        var syncedCount =
            await localDb.Products.CountAsync(x => x.IsSynced) +
            await localDb.Customers.CountAsync(x => x.IsSynced) +
            await localDb.Purchases.CountAsync(x => x.IsSynced) +
            await localDb.Payments.CountAsync(x => x.IsSynced) +
            await localDb.CustomerSupports.CountAsync(x => x.IsSynced) +
            await localDb.AuditLogs.CountAsync(x => x.IsSynced);

        return new SyncStatusDto
        {
            TenantCode = targetTenant,
            IsCloudReachable = true,
            PendingLocalRecords = 0,
            SyncedRecordsCount = syncedCount,
            LastSyncTime = DateTime.UtcNow,
            Message = $"Cloud sync completed successfully for {targetTenant} ({syncedCount} records)."
        };
    }

    private static string GetDeepMessage(Exception ex)
    {
        var current = ex;
        while (current.InnerException != null)
            current = current.InnerException;
        return current.Message;
    }

    private void EnsureAdminOrAbove()
    {
        if (_tenantProvider.CurrentRole is not ("Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Access denied: Admin or Super Admin role required.");
    }

    private string ResolveTargetTenant(string? tenantOverride)
    {
        var raw = (_tenantProvider.CurrentRole == "Super Admin" && !string.IsNullOrWhiteSpace(tenantOverride))
            ? tenantOverride
            : _tenantProvider.CurrentTenant;

        if (string.IsNullOrWhiteSpace(raw) || raw.Equals("ALL", StringComparison.OrdinalIgnoreCase))
            return "TenantA";

        return TenantContextProvider.NormalizeTenant(raw);
    }

    private static async Task BackfillMissingSyncIdsAsync(TenantCrmDbContext localDb)
    {
        bool changed = false;

        foreach (var p in await localDb.Products.Where(x => x.SyncId == Guid.Empty).ToListAsync())
        { p.SyncId = Guid.NewGuid(); changed = true; }

        foreach (var c in await localDb.Customers.Where(x => x.SyncId == Guid.Empty).ToListAsync())
        { c.SyncId = Guid.NewGuid(); changed = true; }

        foreach (var pur in await localDb.Purchases.Where(x => x.SyncId == Guid.Empty).ToListAsync())
        { pur.SyncId = Guid.NewGuid(); changed = true; }

        foreach (var pay in await localDb.Payments.Where(x => x.SyncId == Guid.Empty).ToListAsync())
        { pay.SyncId = Guid.NewGuid(); changed = true; }

        foreach (var sup in await localDb.CustomerSupports.Where(x => x.SyncId == Guid.Empty).ToListAsync())
        { sup.SyncId = Guid.NewGuid(); changed = true; }

        foreach (var aud in await localDb.AuditLogs.Where(x => x.SyncId == Guid.Empty).ToListAsync())
        { aud.SyncId = Guid.NewGuid(); changed = true; }

        if (changed)
            await localDb.SaveChangesAsync();
    }

    private static async Task<Dictionary<int, int>> SyncProductsAsync(TenantCrmDbContext localDb, TenantCrmDbContext cloudDb)
    {
        var localProducts = await localDb.Products.AsNoTracking().ToListAsync();
        var cloudList = await cloudDb.Products.ToListAsync();

        var bySyncId = cloudList.ToDictionary(x => x.SyncId);
        var byCode = cloudList
            .Where(x => !string.IsNullOrWhiteSpace(x.ProductCode))
            .GroupBy(x => x.ProductCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in localProducts)
        {
            Product? existing = null;
            if (bySyncId.TryGetValue(item.SyncId, out var foundById))
                existing = foundById;
            else if (!string.IsNullOrWhiteSpace(item.ProductCode) && byCode.TryGetValue(item.ProductCode, out var foundByCode))
                existing = foundByCode;

            if (existing is not null)
            {
                existing.SyncId = item.SyncId;
                existing.ProductCode = item.ProductCode;
                existing.ProductName = item.ProductName;
                existing.Category = item.Category;
                existing.UnitPrice = item.UnitPrice;
                existing.IsActive = item.IsActive;
                existing.IsArchived = item.IsArchived;
                existing.ArchiveReason = item.ArchiveReason;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.IsSynced = true;
            }
            else
            {
                var added = new Product
                {
                    SyncId = item.SyncId,
                    ProductCode = item.ProductCode,
                    ProductName = item.ProductName,
                    Category = item.Category,
                    UnitPrice = item.UnitPrice,
                    IsActive = item.IsActive,
                    IsArchived = item.IsArchived,
                    ArchiveReason = item.ArchiveReason,
                    UpdatedAt = DateTime.UtcNow,
                    IsSynced = true
                };
                cloudDb.Products.Add(added);
                bySyncId[added.SyncId] = added;
                if (!string.IsNullOrWhiteSpace(added.ProductCode))
                    byCode[added.ProductCode] = added;
            }
        }

        await cloudDb.SaveChangesAsync();

        var cloudLookup = await cloudDb.Products.AsNoTracking().ToDictionaryAsync(x => x.SyncId, x => x.ProductId);
        return localProducts
            .Where(l => cloudLookup.ContainsKey(l.SyncId))
            .ToDictionary(l => l.ProductId, l => cloudLookup[l.SyncId]);
    }

    private static async Task<Dictionary<int, int>> SyncCustomersAsync(TenantCrmDbContext localDb, TenantCrmDbContext cloudDb)
    {
        var localCustomers = await localDb.Customers.AsNoTracking().ToListAsync();
        var cloudCustomers = await cloudDb.Customers.ToDictionaryAsync(x => x.SyncId);

        foreach (var item in localCustomers)
        {
            if (cloudCustomers.TryGetValue(item.SyncId, out var existing))
            {
                existing.FirstName = item.FirstName;
                existing.MiddleName = item.MiddleName;
                existing.LastName = item.LastName;
                existing.EmailAddress = item.EmailAddress;
                existing.LoyaltyPoints = item.LoyaltyPoints;
                existing.IsArchived = item.IsArchived;
                existing.ArchiveReason = item.ArchiveReason;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.IsSynced = true;
            }
            else
            {
                cloudDb.Customers.Add(new Customer
                {
                    SyncId = item.SyncId,
                    FirstName = item.FirstName,
                    MiddleName = item.MiddleName,
                    LastName = item.LastName,
                    EmailAddress = item.EmailAddress,
                    LoyaltyPoints = item.LoyaltyPoints,
                    IsArchived = item.IsArchived,
                    ArchiveReason = item.ArchiveReason,
                    CreatedAt = item.CreatedAt,
                    UpdatedAt = DateTime.UtcNow,
                    IsSynced = true
                });
            }
        }

        await cloudDb.SaveChangesAsync();

        var cloudLookup = await cloudDb.Customers.AsNoTracking().ToDictionaryAsync(x => x.SyncId, x => x.CustomerId);
        return localCustomers
            .Where(l => cloudLookup.ContainsKey(l.SyncId))
            .ToDictionary(l => l.CustomerId, l => cloudLookup[l.SyncId]);
    }

    private static async Task SyncFunctionRoomsAsync(TenantCrmDbContext localDb, TenantCrmDbContext cloudDb)
    {
        var localRooms = await localDb.FunctionRooms.AsNoTracking().ToListAsync();
        var cloudRooms = await cloudDb.FunctionRooms.ToDictionaryAsync(x => x.RoomName);

        foreach (var room in localRooms)
        {
            if (cloudRooms.TryGetValue(room.RoomName, out var existing))
            {
                existing.Capacity = room.Capacity;
                existing.Status = room.Status;
            }
            else
            {
                cloudDb.FunctionRooms.Add(new FunctionRoom
                {
                    RoomName = room.RoomName,
                    Capacity = room.Capacity,
                    Status = room.Status
                });
            }
        }

        await cloudDb.SaveChangesAsync();
    }

    private static async Task<Dictionary<int, int>> SyncPurchasesAsync(
        TenantCrmDbContext localDb,
        TenantCrmDbContext cloudDb,
        Dictionary<int, int> customerIdMap,
        Dictionary<int, int> productIdMap)
    {
        var localPurchases = await localDb.Purchases
            .AsNoTracking()
            .Include(p => p.PurchaseItems)
            .ToListAsync();

        var cloudPurchases = await cloudDb.Purchases
            .Include(p => p.PurchaseItems)
            .ToDictionaryAsync(x => x.SyncId);

        foreach (var item in localPurchases)
        {
            if (!customerIdMap.TryGetValue(item.CustomerId, out var mappedCustomerId))
                continue;

            if (cloudPurchases.TryGetValue(item.SyncId, out var existing))
            {
                existing.CustomerId = mappedCustomerId;
                existing.TotalAmount = item.TotalAmount;
                existing.PaymentMethod = item.PaymentMethod;
                existing.PurchaseDate = item.PurchaseDate;
                existing.IsArchived = item.IsArchived;
                existing.ArchiveReason = item.ArchiveReason;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.IsSynced = true;
            }
            else
            {
                var newPurchase = new Purchase
                {
                    SyncId = item.SyncId,
                    CustomerId = mappedCustomerId,
                    TotalAmount = item.TotalAmount,
                    PaymentMethod = item.PaymentMethod,
                    PurchaseDate = item.PurchaseDate,
                    IsArchived = item.IsArchived,
                    ArchiveReason = item.ArchiveReason,
                    UpdatedAt = DateTime.UtcNow,
                    IsSynced = true
                };

                foreach (var line in item.PurchaseItems)
                {
                    if (productIdMap.TryGetValue(line.ProductId, out var mappedProductId))
                    {
                        newPurchase.PurchaseItems.Add(new PurchaseItem
                        {
                            ProductId = mappedProductId,
                            Quantity = line.Quantity,
                            UnitPrice = line.UnitPrice
                        });
                    }
                }

                cloudDb.Purchases.Add(newPurchase);
            }
        }

        await cloudDb.SaveChangesAsync();

        var cloudLookup = await cloudDb.Purchases.AsNoTracking().ToDictionaryAsync(x => x.SyncId, x => x.PurchaseId);
        return localPurchases
            .Where(l => cloudLookup.ContainsKey(l.SyncId))
            .ToDictionary(l => l.PurchaseId, l => cloudLookup[l.SyncId]);
    }

    private static async Task SyncPaymentsAsync(
        TenantCrmDbContext localDb,
        TenantCrmDbContext cloudDb,
        Dictionary<int, int> purchaseIdMap,
        Dictionary<int, int> customerIdMap)
    {
        var localPayments = await localDb.Payments.AsNoTracking().ToListAsync();
        var cloudList = await cloudDb.Payments.ToListAsync();

        var bySyncId = cloudList.ToDictionary(x => x.SyncId);
        var byTxnId = cloudList
            .Where(x => !string.IsNullOrWhiteSpace(x.TransactionId))
            .GroupBy(x => x.TransactionId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var item in localPayments)
        {
            if (!purchaseIdMap.TryGetValue(item.PurchaseId, out var mappedPurchaseId))
                continue;

            int mappedCustomerId = customerIdMap.TryGetValue(item.CustomerId, out var cid)
                ? cid
                : item.CustomerId;

            var txnId = string.IsNullOrWhiteSpace(item.TransactionId)
                ? $"TXN-{item.SyncId:N}"[..20]
                : item.TransactionId;

            Payment? existing = null;
            if (bySyncId.TryGetValue(item.SyncId, out var foundById))
                existing = foundById;
            else if (byTxnId.TryGetValue(txnId, out var foundByTxn))
                existing = foundByTxn;

            if (existing is not null)
            {
                existing.SyncId = item.SyncId;
                existing.TransactionId = txnId;
                existing.PurchaseId = mappedPurchaseId;
                existing.CustomerId = mappedCustomerId;
                existing.AmountPaid = item.AmountPaid;
                existing.PaymentMethod = item.PaymentMethod;
                existing.Status = item.Status;
                existing.PaymentDate = item.PaymentDate;
                existing.Notes = item.Notes;
                existing.LastModifiedBy = item.LastModifiedBy;
                existing.LastModifiedAt = item.LastModifiedAt;
                existing.LastActionReason = item.LastActionReason;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.IsSynced = true;
            }
            else
            {
                var added = new Payment
                {
                    SyncId = item.SyncId,
                    TransactionId = txnId,
                    PurchaseId = mappedPurchaseId,
                    CustomerId = mappedCustomerId,
                    AmountPaid = item.AmountPaid,
                    PaymentMethod = item.PaymentMethod,
                    Status = item.Status,
                    PaymentDate = item.PaymentDate,
                    Notes = item.Notes,
                    RecordedBy = item.RecordedBy,
                    LastModifiedBy = item.LastModifiedBy,
                    LastModifiedAt = item.LastModifiedAt,
                    LastActionReason = item.LastActionReason,
                    UpdatedAt = DateTime.UtcNow,
                    IsSynced = true
                };
                cloudDb.Payments.Add(added);
                bySyncId[added.SyncId] = added;
                byTxnId[txnId] = added;
            }
        }

        await cloudDb.SaveChangesAsync();
    }

    private static async Task SyncSupportTicketsAsync(TenantCrmDbContext localDb, TenantCrmDbContext cloudDb)
    {
        var localTickets = await localDb.CustomerSupports.AsNoTracking().ToListAsync();
        var cloudTickets = await cloudDb.CustomerSupports.ToDictionaryAsync(x => x.SyncId);

        foreach (var item in localTickets)
        {
            if (cloudTickets.TryGetValue(item.SyncId, out var existing))
            {
                existing.CustomerName = item.CustomerName;
                existing.Type = item.Type;
                existing.Message = item.Message;
                existing.Status = item.Status;
                existing.IsArchived = item.IsArchived;
                existing.ArchiveReason = item.ArchiveReason;
                existing.UpdatedAt = DateTime.UtcNow;
                existing.IsSynced = true;
            }
            else
            {
                cloudDb.CustomerSupports.Add(new CustomerSupport
                {
                    SyncId = item.SyncId,
                    CustomerName = item.CustomerName,
                    Type = item.Type,
                    Message = item.Message,
                    Status = item.Status,
                    CreatedAt = item.CreatedAt,
                    IsArchived = item.IsArchived,
                    ArchiveReason = item.ArchiveReason,
                    UpdatedAt = DateTime.UtcNow,
                    IsSynced = true
                });
            }
        }

        await cloudDb.SaveChangesAsync();
    }

    private static async Task SyncAuditLogsAsync(TenantCrmDbContext localDb, TenantCrmDbContext cloudDb)
    {
        var unsyncedLogs = await localDb.AuditLogs
            .AsNoTracking()
            .ToListAsync();

        var existingCloudIds = await cloudDb.AuditLogs
            .Select(x => x.SyncId)
            .ToHashSetAsync();

        foreach (var log in unsyncedLogs)
        {
            if (existingCloudIds.Contains(log.SyncId))
                continue;

            cloudDb.AuditLogs.Add(new AuditLog
            {
                SyncId = log.SyncId,
                TenantCode = log.TenantCode,
                EntityType = log.EntityType,
                EntityId = log.EntityId,
                EntityName = log.EntityName,
                Action = log.Action,
                Reason = log.Reason,
                PreviousValues = log.PreviousValues,
                UpdatedValues = log.UpdatedValues,
                PerformedBy = log.PerformedBy,
                ActorRole = log.ActorRole,
                PerformedAt = log.PerformedAt,
                UpdatedAt = DateTime.UtcNow,
                IsSynced = true
            });
        }

        await cloudDb.SaveChangesAsync();
    }

    private static async Task MarkAllLocalSyncedAsync(TenantCrmDbContext localDb)
    {
        var now = DateTime.UtcNow;

        await localDb.Products.Where(x => !x.IsSynced)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSynced, true).SetProperty(p => p.UpdatedAt, now));

        await localDb.Customers.Where(x => !x.IsSynced)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSynced, true).SetProperty(p => p.UpdatedAt, now));

        await localDb.Purchases.Where(x => !x.IsSynced)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSynced, true).SetProperty(p => p.UpdatedAt, now));

        await localDb.Payments.Where(x => !x.IsSynced)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSynced, true).SetProperty(p => p.UpdatedAt, now));

        await localDb.CustomerSupports.Where(x => !x.IsSynced)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSynced, true).SetProperty(p => p.UpdatedAt, now));

        await localDb.AuditLogs.Where(x => !x.IsSynced)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSynced, true).SetProperty(p => p.UpdatedAt, now));
    }
}