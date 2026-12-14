using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Dtos;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.data;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.api.Services;

public interface IAuthService
{
    Task<LoginResponseDto?> LoginAsync(LoginRequest request);
}

public interface IAccountService
{
    Task<List<AccountDto>> GetAccountsAsync();
    Task<AccountDto> CreateAccountAsync(AccountCreateRequest req);
    Task<AccountDto?> UpdateAccountAsync(int id, AccountUpdateRequest req);
    Task<bool> ResetPasswordAsync(int id, ResetPasswordRequest req);
    Task<bool> DeleteAccountAsync(int id);
}

public interface IBranchService
{
    Task<List<Company>> GetAllAsync();
    Task<Company> SaveAsync(Company branch);
}

public interface ISystemSettingsService
{
    Task<List<SystemSetting>> GetAllAsync();
    Task<SystemSetting?> UpdateValueAsync(int id, string settingValue);
}

public interface IFunctionRoomService
{
    Task<List<FunctionRoom>> GetAllAsync();
    Task<FunctionRoom> SaveAsync(FunctionRoom room);
}

public class AuthService(MasterCrmDBContext masterDb, SessionTokenService tokenService) : IAuthService
{
    public async Task<LoginResponseDto?> LoginAsync(LoginRequest request)
    {
        var user = await masterDb.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == request.Username.Trim() && !u.IsArchived && u.IsActive);

        if (user is null || !PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            return null;

        if (user.Role != "Super Admin" && string.IsNullOrWhiteSpace(user.TenantCode))
            throw new UnauthorizedAccessException("Account is not assigned to a tenant. Contact Super Admin.");

        var payload = new AuthSessionPayload(
            user.AppUserId,
            user.Username,
            user.FullName,
            user.Role,
            user.TenantCode,
            DateTime.UtcNow.AddHours(12));

        return new LoginResponseDto
        {
            Token = tokenService.CreateToken(payload),
            UserId = user.AppUserId,
            Username = user.Username,
            FullName = user.FullName,
            Role = user.Role,
            TenantCode = user.TenantCode
        };
    }
}

public class AccountService(
    MasterCrmDBContext masterDb,
    ITenantContextProvider tenantProvider) : IAccountService
{
    private static AccountDto ToSafeDto(AppUser u) => new()
    {
        AppUserId = u.AppUserId,
        Username = u.Username,
        FullName = u.FullName,
        Role = u.Role,
        TenantCode = u.TenantCode,
        IsActive = u.IsActive
    };

    public async Task<List<AccountDto>> GetAccountsAsync()
    {
        if (!tenantProvider.IsAuthenticated)
            throw new UnauthorizedAccessException("Authentication required.");

        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        var query = masterDb.AppUsers.AsNoTracking().Where(u => !u.IsArchived);

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            var admins = await query.Where(u => u.Role == "Admin").OrderBy(u => u.TenantCode).ToListAsync();
            return admins.Select(ToSafeDto).ToList();
        }

        var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
        var staffAndManagers = await query
            .Where(u => u.TenantCode == myTenant && (u.Role == "Manager" || u.Role == "Staff"))
            .OrderBy(u => u.Role)
            .ToListAsync();
        return staffAndManagers.Select(ToSafeDto).ToList();
    }

    public async Task<AccountDto> CreateAccountAsync(AccountCreateRequest req)
    {
        if (!tenantProvider.IsAuthenticated)
            throw new UnauthorizedAccessException("Authentication required.");

        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        var username = req.Username.Trim();
        if (await masterDb.AppUsers.AnyAsync(u => u.Username == username && !u.IsArchived))
            throw new InvalidOperationException("Username already exists.");

        string assignedTenant;
        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (req.Role != "Admin")
                throw new UnauthorizedAccessException("Super Admin can only create Admin accounts in Account Management.");
            assignedTenant = TenantContextProvider.NormalizeTenant(req.TenantCode);
        }
        else
        {
            if (req.Role is not ("Manager" or "Staff"))
                throw new UnauthorizedAccessException("Admins can only create Manager or Staff accounts.");
            assignedTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
        }

        var user = new AppUser
        {
            Username = username,
            FullName = req.FullName.Trim(),
            PasswordHash = PasswordHasher.HashPassword(req.Password),
            Role = req.Role,
            TenantCode = assignedTenant,
            IsActive = true,
            UpdatedAt = DateTime.UtcNow
        };

        masterDb.AppUsers.Add(user);
        await masterDb.SaveChangesAsync();

        masterDb.AuditLogs.Add(new AuditLog
        {
            TenantCode = assignedTenant,
            EntityType = "AppUser",
            EntityId = user.AppUserId,
            EntityName = $"{user.Username} ({user.Role})",
            Action = "Created",
            Reason = $"Created {user.Role} account for {assignedTenant}",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });
        await masterDb.SaveChangesAsync();

        return ToSafeDto(user);
    }

    public async Task<AccountDto?> UpdateAccountAsync(int id, AccountUpdateRequest req)
    {
        if (!tenantProvider.IsAuthenticated)
            throw new UnauthorizedAccessException("Authentication required.");

        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        var target = await masterDb.AppUsers.FirstOrDefaultAsync(u => u.AppUserId == id && !u.IsArchived);
        if (target is null) return null;

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (target.Role != "Admin" || req.Role != "Admin")
                throw new UnauthorizedAccessException("Super Admin can only edit Admin accounts here.");
            target.TenantCode = TenantContextProvider.NormalizeTenant(req.TenantCode);
        }
        else
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            if (target.TenantCode != myTenant || target.Role is not ("Manager" or "Staff"))
                throw new UnauthorizedAccessException("Cross-tenant or privileged account modification blocked.");
            if (req.Role is not ("Manager" or "Staff"))
                throw new UnauthorizedAccessException("Admins can only assign Manager or Staff roles.");
            target.TenantCode = myTenant;
        }

        target.FullName = req.FullName.Trim();
        target.Role = req.Role;
        target.IsActive = req.IsActive;
        if (!string.IsNullOrWhiteSpace(req.NewPassword))
            target.PasswordHash = PasswordHasher.HashPassword(req.NewPassword);
        target.UpdatedAt = DateTime.UtcNow;

        masterDb.AuditLogs.Add(new AuditLog
        {
            TenantCode = target.TenantCode ?? string.Empty,
            EntityType = "AppUser",
            EntityId = target.AppUserId,
            EntityName = $"{target.Username} ({target.Role})",
            Action = "Updated",
            Reason = "Updated user account details",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });

        await masterDb.SaveChangesAsync();
        return ToSafeDto(target);
    }

    public async Task<bool> ResetPasswordAsync(int id, ResetPasswordRequest req)
    {
        if (!tenantProvider.IsAuthenticated)
            throw new UnauthorizedAccessException("Authentication required.");

        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        var target = await masterDb.AppUsers.FirstOrDefaultAsync(u => u.AppUserId == id && !u.IsArchived);
        if (target is null) return false;

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (target.Role != "Admin")
                throw new UnauthorizedAccessException("Super Admin resets Admin passwords only.");
        }
        else
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            if (target.TenantCode != myTenant || target.Role is not ("Manager" or "Staff"))
                throw new UnauthorizedAccessException("Cannot reset password outside your tenant.");
        }

        target.PasswordHash = PasswordHasher.HashPassword(req.NewPassword);
        target.UpdatedAt = DateTime.UtcNow;

        masterDb.AuditLogs.Add(new AuditLog
        {
            TenantCode = target.TenantCode ?? string.Empty,
            EntityType = "AppUser",
            EntityId = target.AppUserId,
            EntityName = target.Username,
            Action = "PasswordReset",
            Reason = "Account password reset by administrator",
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });

        await masterDb.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAccountAsync(int id)
    {
        if (!tenantProvider.IsAuthenticated)
            throw new UnauthorizedAccessException("Authentication required.");

        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        var target = await masterDb.AppUsers.FirstOrDefaultAsync(u => u.AppUserId == id && !u.IsArchived);
        if (target is null) return false;

        if (tenantProvider.CurrentRole == "Super Admin")
        {
            if (target.Role != "Admin")
                throw new UnauthorizedAccessException("Super Admin can only delete Admin accounts here.");
        }
        else
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            if (target.TenantCode != myTenant || target.Role is not ("Manager" or "Staff"))
                throw new UnauthorizedAccessException("Cannot delete accounts belonging to another tenant.");
        }

        target.IsArchived = true;
        target.IsActive = false;
        target.ArchivedAt = DateTime.UtcNow;
        target.ArchiveReason = $"Deleted by {tenantProvider.CurrentActor} ({tenantProvider.CurrentRole})";
        target.UpdatedAt = DateTime.UtcNow;

        masterDb.AuditLogs.Add(new AuditLog
        {
            TenantCode = target.TenantCode ?? string.Empty,
            EntityType = "AppUser",
            EntityId = target.AppUserId,
            EntityName = target.Username,
            Action = "Archived",
            Reason = target.ArchiveReason,
            PerformedBy = tenantProvider.CurrentActor,
            ActorRole = tenantProvider.CurrentRole,
            PerformedAt = DateTime.UtcNow
        });

        await masterDb.SaveChangesAsync();
        return true;
    }
}

public class BranchService(MasterCrmDBContext masterDb, ITenantContextProvider tenantProvider) : IBranchService
{
    public async Task<List<Company>> GetAllAsync()
    {
        var query = masterDb.Companies.AsNoTracking();
        if (tenantProvider.CurrentRole != "Super Admin")
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            query = query.Where(c => c.CompanyCode == myTenant);
        }
        return await query.OrderBy(c => c.CompanyCode).ToListAsync();
    }

    public async Task<Company> SaveAsync(Company branch)
    {
        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        branch.CompanyName = branch.CompanyName.Trim();
        if (string.IsNullOrWhiteSpace(branch.CompanyName))
            throw new ArgumentException("Branch name is required.");

        if (tenantProvider.CurrentRole != "Super Admin")
        {
            var myTenant = TenantContextProvider.NormalizeTenant(tenantProvider.CurrentTenant);
            var ownCompany = await masterDb.Companies.FirstOrDefaultAsync(c => c.CompanyCode == myTenant)
                             ?? throw new InvalidOperationException("Tenant organization record not found.");

            if (branch.CompanyId != 0 && branch.CompanyId != ownCompany.CompanyId)
                throw new UnauthorizedAccessException("Cross-tenant branch modification is forbidden.");

            ownCompany.CompanyName = branch.CompanyName;
            await masterDb.SaveChangesAsync();
            return ownCompany;
        }

        var normalizedCode = TenantContextProvider.NormalizeTenant(branch.CompanyCode);
        if (branch.CompanyId == 0)
        {
            if (await masterDb.Companies.AnyAsync(c => c.CompanyCode == normalizedCode))
                throw new InvalidOperationException($"Tenant/Branch code '{normalizedCode}' already exists.");

            branch.CompanyCode = normalizedCode;
            branch.CreatedAt = DateTime.UtcNow;
            masterDb.Companies.Add(branch);
            await masterDb.SaveChangesAsync();

            DatabaseInitializer.InitializeTenantDatabase(tenantProvider, normalizedCode);

            var defaultPlan = await masterDb.SubscriptionPlans
                .AsNoTracking()
                .OrderBy(p => p.MonthlyPrice)
                .FirstOrDefaultAsync();

            if (defaultPlan != null && !await masterDb.TenantSubscriptions.AnyAsync(s => s.TenantCode == normalizedCode))
            {
                masterDb.TenantSubscriptions.Add(new TenantSubscription
                {
                    TenantCode = normalizedCode,
                    SubscriptionPlanId = defaultPlan.SubscriptionPlanId,
                    Status = "Active",
                    StartDate = DateTime.UtcNow.Date,
                    EndDate = DateTime.UtcNow.Date.AddYears(1),
                    UpdatedAt = DateTime.UtcNow,
                    UpdatedBy = tenantProvider.CurrentActor
                });
                await masterDb.SaveChangesAsync();
            }
        }
        else
        {
            var existing = await masterDb.Companies.FindAsync(branch.CompanyId)
                           ?? throw new InvalidOperationException("Tenant/Branch not found.");
            existing.CompanyName = branch.CompanyName;
            existing.IsActive = branch.IsActive;
            await masterDb.SaveChangesAsync();
            branch = existing;
        }

        return branch;
    }
}

public class SystemSettingsService(MasterCrmDBContext masterDb, ITenantContextProvider tenantProvider) : ISystemSettingsService
{
    public async Task<List<SystemSetting>> GetAllAsync() =>
        await masterDb.SystemSettings.AsNoTracking().OrderBy(s => s.SettingKey).ToListAsync();

    public async Task<SystemSetting?> UpdateValueAsync(int id, string settingValue)
    {
        RoleGuard.EnsureSuperAdmin(tenantProvider);

        var existing = await masterDb.SystemSettings.FindAsync(id);
        if (existing is null) return null;

        existing.SettingValue = settingValue.Trim();
        existing.UpdatedAt = DateTime.UtcNow;
        await masterDb.SaveChangesAsync();
        return existing;
    }
}

public class FunctionRoomService(ITenantContextProvider tenantProvider) : IFunctionRoomService
{
    public async Task<List<FunctionRoom>> GetAllAsync()
    {
        using var db = tenantProvider.CreateActiveDbContext();
        return await db.FunctionRooms.AsNoTracking().Where(r => !r.IsArchived).OrderBy(r => r.RoomName).ToListAsync();
    }

    public async Task<FunctionRoom> SaveAsync(FunctionRoom room)
    {
        RoleGuard.EnsureAdminOrAbove(tenantProvider);

        room.RoomName = room.RoomName.Trim();
        if (string.IsNullOrWhiteSpace(room.RoomName))
            throw new ArgumentException("Function room name is required.");

        using var db = tenantProvider.CreateActiveDbContext();
        room.UpdatedAt = DateTime.UtcNow;
        room.IsSynced = false;

        if (room.FunctionRoomId == 0)
        {
            db.FunctionRooms.Add(room);
        }
        else
        {
            var existing = await db.FunctionRooms.FindAsync(room.FunctionRoomId)
                           ?? throw new InvalidOperationException("Function room not found.");
            existing.RoomName = room.RoomName;
            existing.Capacity = room.Capacity;
            existing.Status = room.Status;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.IsSynced = false;
            room = existing;
        }

        await db.SaveChangesAsync();
        return room;
    }
}