using System;
using System.Linq;
using CRMCoffeeShop.domain.entities;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.infrastructure.data
{
    public static class DatabaseInitializer
    {
        public static void InitializeAll(MasterCrmDBContext masterDb, ITenantContextProvider tenantProvider)
        {
            if (masterDb.Database.GetPendingMigrations().Any())
                masterDb.Database.Migrate();
            else
                masterDb.Database.EnsureCreated();

            if (!masterDb.Companies.Any())
            {
                masterDb.Companies.AddRange(
                    new Company { CompanyCode = "TenantA", CompanyName = "Kopi & Co - Downtown Flagship (Tenant A)", IsActive = true },
                    new Company { CompanyCode = "TenantB", CompanyName = "Kopi & Co - Uptown Roastery (Tenant B)", IsActive = true },
                    new Company { CompanyCode = "TenantC", CompanyName = "Kopi & Co - Seaside Express (Tenant C)", IsActive = true }
                );
                masterDb.SaveChanges();
            }

            if (!masterDb.SystemSettings.Any())
            {
                masterDb.SystemSettings.AddRange(
                    new SystemSetting { SettingKey = "InactiveDaysThreshold", SettingValue = "30", Description = "Days without purchase before customer is classified as Inactive" },
                    new SystemSetting { SettingKey = "HighValueSpendThreshold", SettingValue = "50", Description = "Minimum cumulative spend to qualify as High-Value customer" },
                    new SystemSetting { SettingKey = "HighValueMinPurchases", SettingValue = "5", Description = "Minimum purchases to qualify as High-Value customer" },
                    new SystemSetting { SettingKey = "PointsPerCurrencyUnit", SettingValue = "1", Description = "Loyalty points earned per currency unit spent" }
                );
                masterDb.SaveChanges();
            }

            if (!masterDb.AppUsers.Any())
            {
                masterDb.AppUsers.AddRange(
                    new AppUser { Username = "superadmin", FullName = "System Owner", PasswordHash = PasswordHasher.HashPassword("Admin@123"), Role = "Super Admin", TenantCode = "ALL", IsActive = true },
                    new AppUser { Username = "admin_a", FullName = "Admin Tenant A", PasswordHash = PasswordHasher.HashPassword("Admin@123"), Role = "Admin", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "admin_b", FullName = "Admin Tenant B", PasswordHash = PasswordHasher.HashPassword("Admin@123"), Role = "Admin", TenantCode = "TenantB", IsActive = true },
                    new AppUser { Username = "admin_c", FullName = "Admin Tenant C", PasswordHash = PasswordHasher.HashPassword("Admin@123"), Role = "Admin", TenantCode = "TenantC", IsActive = true },
                    new AppUser { Username = "manager_a", FullName = "Manager Tenant A", PasswordHash = PasswordHasher.HashPassword("Manager@123"), Role = "Manager", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "staff_a", FullName = "Staff Tenant A", PasswordHash = PasswordHasher.HashPassword("Staff@123"), Role = "Staff", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "manager_b", FullName = "Manager Tenant B", PasswordHash = PasswordHasher.HashPassword("Manager@123"), Role = "Manager", TenantCode = "TenantB", IsActive = true },
                    new AppUser { Username = "staff_b", FullName = "Staff Tenant B", PasswordHash = PasswordHasher.HashPassword("Staff@123"), Role = "Staff", TenantCode = "TenantB", IsActive = true },
                    new AppUser { Username = "manager_c", FullName = "Manager Tenant C", PasswordHash = PasswordHasher.HashPassword("Manager@123"), Role = "Manager", TenantCode = "TenantC", IsActive = true },
                    new AppUser { Username = "staff_c", FullName = "Staff Tenant C", PasswordHash = PasswordHasher.HashPassword("Staff@123"), Role = "Staff", TenantCode = "TenantC", IsActive = true }
                );
                masterDb.SaveChanges();
            }

            foreach (var tenant in new[] { "TenantA", "TenantB", "TenantC" })
            {
                try
                {
                    using var tenantDb = tenantProvider.CreateLocalSqlDbContext(tenant);
                    if (tenantDb.Database.GetPendingMigrations().Any())
                        tenantDb.Database.Migrate();
                    else
                        tenantDb.Database.EnsureCreated();

                    EnsureExtendedSchemaAndBackfill(tenantDb, tenant);

                    if (!tenantDb.Products.Any())
                    {
                        tenantDb.Products.AddRange(
                            new Product { ProductCode = $"{tenant}-ESP01", ProductName = "Caramel Macchiato", Category = "Espresso", UnitPrice = 4.75m, IsActive = true },
                            new Product { ProductCode = $"{tenant}-CLD02", ProductName = "Vanilla Sweet Cream Cold Brew", Category = "Cold Brew", UnitPrice = 4.50m, IsActive = true },
                            new Product { ProductCode = $"{tenant}-MTC03", ProductName = "Ceremonial Matcha Latte", Category = "Tea & Matcha", UnitPrice = 5.25m, IsActive = true },
                            new Product { ProductCode = $"{tenant}-PST04", ProductName = "Butter Croissant", Category = "Pastry", UnitPrice = 3.50m, IsActive = true }
                        );
                        tenantDb.SaveChanges();
                    }

                    if (!tenantDb.LoyaltyRewards.Any())
                    {
                        tenantDb.LoyaltyRewards.AddRange(
                            new LoyaltyReward { RewardName = "Free Handcrafted Espresso", Description = "Redeem for any regular espresso beverage.", PointsRequired = 25, RewardValueDisplay = "1 Free Drink", IsActive = true },
                            new LoyaltyReward { RewardName = "Complimentary Butter Croissant", Description = "Freshly baked pastry reward.", PointsRequired = 15, RewardValueDisplay = "1 Free Pastry", IsActive = true },
                            new LoyaltyReward { RewardName = "20% Off Next Order", Description = "Loyalty member appreciation discount.", PointsRequired = 40, RewardValueDisplay = "20% OFF", IsActive = true }
                        );
                        tenantDb.SaveChanges();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[DB Init Warning] {tenant}: {ex.Message}");
                }
            }
        }

        private static void EnsureExtendedSchemaAndBackfill(TenantCrmDbContext db, string tenant)
        {
            const string schemaSql = @"
IF OBJECT_ID(N'[dbo].[Payments]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[Payments] (
        [PaymentId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [TransactionId] NVARCHAR(60) NOT NULL,
        [PurchaseId] INT NOT NULL,
        [CustomerId] INT NOT NULL,
        [AmountPaid] DECIMAL(18,2) NOT NULL,
        [PaymentMethod] NVARCHAR(50) NOT NULL,
        [PaymentDate] DATETIME2 NOT NULL,
        [Status] NVARCHAR(30) NOT NULL DEFAULT N'Completed',
        [Notes] NVARCHAR(500) NULL,
        [RecordedBy] NVARCHAR(100) NOT NULL DEFAULT N'System',
        [LastModifiedBy] NVARCHAR(100) NULL,
        [LastModifiedAt] DATETIME2 NULL,
        [LastActionReason] NVARCHAR(500) NULL,
        [SyncId] UNIQUEIDENTIFIER NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL,
        [IsSynced] BIT NOT NULL DEFAULT 0,
        CONSTRAINT [UQ_Payments_TransactionId] UNIQUE ([TransactionId]),
        CONSTRAINT [UQ_Payments_SyncId] UNIQUE ([SyncId]),
        CONSTRAINT [FK_Payments_Purchases_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [dbo].[Purchases]([PurchaseId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Payments_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [dbo].[Customers]([CustomerId]) ON DELETE NO ACTION
    );
END

IF COL_LENGTH('dbo.Promotions', 'Description') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [Description] NVARCHAR(500) NOT NULL DEFAULT N'';
IF COL_LENGTH('dbo.Promotions', 'TargetSegment') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [TargetSegment] NVARCHAR(50) NOT NULL DEFAULT N'All';
IF COL_LENGTH('dbo.Promotions', 'StartDate') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [StartDate] DATETIME2 NOT NULL DEFAULT GETUTCDATE();
IF COL_LENGTH('dbo.Promotions', 'EndDate') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [EndDate] DATETIME2 NOT NULL DEFAULT DATEADD(day, 30, GETUTCDATE());

IF OBJECT_ID(N'[dbo].[LoyaltyRewards]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[LoyaltyRewards] (
        [LoyaltyRewardId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [RewardName] NVARCHAR(200) NOT NULL,
        [Description] NVARCHAR(500) NOT NULL DEFAULT N'',
        [PointsRequired] INT NOT NULL,
        [RewardValueDisplay] NVARCHAR(100) NOT NULL DEFAULT N'',
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [SyncId] UNIQUEIDENTIFIER NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL,
        [IsSynced] BIT NOT NULL DEFAULT 0
    );
END

IF OBJECT_ID(N'[dbo].[RewardRedemptions]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[RewardRedemptions] (
        [RewardRedemptionId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CustomerId] INT NOT NULL,
        [LoyaltyRewardId] INT NOT NULL,
        [RewardName] NVARCHAR(200) NOT NULL,
        [PointsUsed] INT NOT NULL,
        [RedeemedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [RedeemedBy] NVARCHAR(100) NOT NULL DEFAULT N'System',
        [SyncId] UNIQUEIDENTIFIER NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL,
        [IsSynced] BIT NOT NULL DEFAULT 0,
        CONSTRAINT [FK_RewardRedemptions_Customers] FOREIGN KEY ([CustomerId]) REFERENCES [dbo].[Customers]([CustomerId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_RewardRedemptions_LoyaltyRewards] FOREIGN KEY ([LoyaltyRewardId]) REFERENCES [dbo].[LoyaltyRewards]([LoyaltyRewardId]) ON DELETE NO ACTION
    );
END

IF OBJECT_ID(N'[dbo].[PromotionAssignments]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[PromotionAssignments] (
        [PromotionAssignmentId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [PromotionId] INT NOT NULL,
        [CustomerId] INT NOT NULL,
        [AssignedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [AssignedBy] NVARCHAR(100) NOT NULL DEFAULT N'System',
        [HasPurchasedAfter] BIT NOT NULL DEFAULT 0,
        [ResultingPurchaseId] INT NULL,
        [ResultingPurchaseDate] DATETIME2 NULL,
        [SyncId] UNIQUEIDENTIFIER NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL,
        [IsSynced] BIT NOT NULL DEFAULT 0,
        CONSTRAINT [FK_PromotionAssignments_Promotions] FOREIGN KEY ([PromotionId]) REFERENCES [dbo].[Promotions]([PromotionId]) ON DELETE CASCADE,
        CONSTRAINT [FK_PromotionAssignments_Customers] FOREIGN KEY ([CustomerId]) REFERENCES [dbo].[Customers]([CustomerId]) ON DELETE NO ACTION
    );
END

IF OBJECT_ID(N'[dbo].[BiActionRecords]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[BiActionRecords] (
        [BiActionRecordId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [ActionKey] NVARCHAR(100) NOT NULL,
        [Status] NVARCHAR(30) NOT NULL DEFAULT N'Pending',
        [UpdatedBy] NVARCHAR(100) NOT NULL DEFAULT N'System',
        [SyncId] UNIQUEIDENTIFIER NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL,
        [IsSynced] BIT NOT NULL DEFAULT 0,
        CONSTRAINT [UQ_BiActionRecords_ActionKey] UNIQUE ([ActionKey])
    );
END";
            db.Database.ExecuteSqlRaw(schemaSql);

            var unlinkedPurchases = db.Purchases
                .Where(p => !db.Payments.Any(pay => pay.PurchaseId == p.PurchaseId))
                .ToList();

            if (unlinkedPurchases.Count > 0)
            {
                foreach (var p in unlinkedPurchases)
                {
                    db.Payments.Add(new Payment
                    {
                        TransactionId = $"TXN-{tenant.ToUpperInvariant()}-{p.PurchaseDate:yyyyMMdd}-{p.PurchaseId:D4}",
                        PurchaseId = p.PurchaseId,
                        CustomerId = p.CustomerId,
                        AmountPaid = p.TotalAmount,
                        PaymentMethod = string.IsNullOrWhiteSpace(p.PaymentMethod) ? "Cash" : p.PaymentMethod,
                        PaymentDate = p.PurchaseDate,
                        Status = p.IsArchived ? "Voided" : "Completed",
                        Notes = "Recorded via Purchase Checkout",
                        RecordedBy = "System",
                        LastActionReason = p.IsArchived ? p.ArchiveReason : null,
                        UpdatedAt = DateTime.UtcNow,
                        IsSynced = false
                    });
                }
                db.SaveChanges();
            }
        }
    }
}