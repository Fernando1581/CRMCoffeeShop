using System;
using System.Collections.Generic;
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

            EnsureMasterSubscriptionSchema(masterDb);

            if (!masterDb.Companies.Any())
            {
                masterDb.Companies.AddRange(
                    new Company { CompanyCode = "TenantA", CompanyName = "Kopi & Co - Downtown Flagship (Tenant A)", IsActive = true },
                    new Company { CompanyCode = "TenantB", CompanyName = "Kopi & Co - Uptown Roastery (Tenant B)", IsActive = true },
                    new Company { CompanyCode = "TenantC", CompanyName = "Kopi & Co - Seaside Express (Tenant C)", IsActive = true }
                );
                masterDb.SaveChanges();
            }

            SeedDefaultSubscriptions(masterDb);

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

            var tenantCodes = masterDb.Companies
                .AsNoTracking()
                .Select(c => c.CompanyCode)
                .ToList();

            if (tenantCodes.Count == 0)
                tenantCodes = new List<string> { "TenantA", "TenantB", "TenantC" };

            foreach (var tenant in tenantCodes)
            {
                InitializeTenantDatabase(tenantProvider, tenant);
            }
        }

        public static void InitializeTenantDatabase(ITenantContextProvider tenantProvider, string tenant)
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

        private static void EnsureMasterSubscriptionSchema(MasterCrmDBContext masterDb)
        {
            const string subscriptionSchemaSql = @"
IF OBJECT_ID(N'[dbo].[SubscriptionPlans]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[SubscriptionPlans] (
        [SubscriptionPlanId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [PlanCode] NVARCHAR(50) NOT NULL,
        [PlanName] NVARCHAR(120) NOT NULL,
        [Description] NVARCHAR(500) NOT NULL DEFAULT N'',
        [MonthlyPrice] DECIMAL(18,2) NOT NULL DEFAULT 0,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT [UQ_SubscriptionPlans_PlanCode] UNIQUE ([PlanCode])
    );
END

IF OBJECT_ID(N'[dbo].[SubscriptionPlanFeatures]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[SubscriptionPlanFeatures] (
        [SubscriptionPlanFeatureId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [SubscriptionPlanId] INT NOT NULL,
        [FeatureKey] NVARCHAR(60) NOT NULL,
        [IsEnabled] BIT NOT NULL DEFAULT 1,
        CONSTRAINT [UQ_SubscriptionPlanFeatures_Plan_Key] UNIQUE ([SubscriptionPlanId], [FeatureKey]),
        CONSTRAINT [FK_SubscriptionPlanFeatures_Plans] FOREIGN KEY ([SubscriptionPlanId])
            REFERENCES [dbo].[SubscriptionPlans]([SubscriptionPlanId]) ON DELETE CASCADE
    );
END

IF OBJECT_ID(N'[dbo].[TenantSubscriptions]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[TenantSubscriptions] (
        [TenantSubscriptionId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [TenantCode] NVARCHAR(50) NOT NULL,
        [SubscriptionPlanId] INT NOT NULL,
        [Status] NVARCHAR(30) NOT NULL DEFAULT N'Active',
        [StartDate] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [EndDate] DATETIME2 NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedBy] NVARCHAR(100) NOT NULL DEFAULT N'System',
        CONSTRAINT [UQ_TenantSubscriptions_TenantCode] UNIQUE ([TenantCode]),
        CONSTRAINT [FK_TenantSubscriptions_Plans] FOREIGN KEY ([SubscriptionPlanId])
            REFERENCES [dbo].[SubscriptionPlans]([SubscriptionPlanId]) ON DELETE NO ACTION
    );
END";
            masterDb.Database.ExecuteSqlRaw(subscriptionSchemaSql);
        }

        private static void SeedDefaultSubscriptions(MasterCrmDBContext masterDb)
        {
            if (!masterDb.SubscriptionPlans.Any())
            {
                var basicPlan = new SubscriptionPlan
                {
                    PlanCode = "BASIC",
                    PlanName = "Basic Core CRM",
                    Description = "Essential CRM modules: Customers, Purchases, Payments, Products, Support, Loyalty & Promotions.",
                    MonthlyPrice = 29.00m,
                    IsActive = true
                };

                var standardPlan = new SubscriptionPlan
                {
                    PlanCode = "STANDARD",
                    PlanName = "Standard Growth",
                    Description = "Core CRM plus Business Intelligence Dashboard, Advanced Reports, and Function Rooms.",
                    MonthlyPrice = 79.00m,
                    IsActive = true,
                    Features = new List<SubscriptionPlanFeature>
                    {
                        new() { FeatureKey = SubscriptionFeatureKeys.BiAnalytics, IsEnabled = true },
                        new() { FeatureKey = SubscriptionFeatureKeys.AdvancedReports, IsEnabled = true },
                        new() { FeatureKey = SubscriptionFeatureKeys.FunctionRooms, IsEnabled = true }
                    }
                };

                var enterprisePlan = new SubscriptionPlan
                {
                    PlanCode = "ENTERPRISE",
                    PlanName = "Enterprise Full Suite",
                    Description = "All Core CRM modules plus BI Analytics, Advanced Reports, Branch Management, Function Rooms, and Cloud Sync.",
                    MonthlyPrice = 149.00m,
                    IsActive = true,
                    Features = SubscriptionFeatureKeys.Catalog
                        .Select(f => new SubscriptionPlanFeature { FeatureKey = f.Key, IsEnabled = true })
                        .ToList()
                };

                masterDb.SubscriptionPlans.AddRange(basicPlan, standardPlan, enterprisePlan);
                masterDb.SaveChanges();
            }

            var enterprisePlanForActions = masterDb.SubscriptionPlans
                .FirstOrDefault(p => p.PlanCode == "ENTERPRISE");
            foreach (var plan in masterDb.SubscriptionPlans.ToList())
            {
                var existingActions = masterDb.SubscriptionPlanFeatures
                    .FirstOrDefault(f => f.SubscriptionPlanId == plan.SubscriptionPlanId &&
                                         f.FeatureKey == SubscriptionFeatureKeys.Actions);
                if (existingActions == null)
                {
                    masterDb.SubscriptionPlanFeatures.Add(new SubscriptionPlanFeature
                    {
                        SubscriptionPlanId = plan.SubscriptionPlanId,
                        FeatureKey = SubscriptionFeatureKeys.Actions,
                        IsEnabled = enterprisePlanForActions != null &&
                                    plan.SubscriptionPlanId == enterprisePlanForActions.SubscriptionPlanId
                    });
                }
            }
            masterDb.SaveChanges();

            var plansByCode = masterDb.SubscriptionPlans
                .AsNoTracking()
                .ToDictionary(p => p.PlanCode, p => p.SubscriptionPlanId, StringComparer.OrdinalIgnoreCase);

            if (plansByCode.Count == 0) return;

            int fallbackPlanId = plansByCode.Values.First();
            int enterpriseId = plansByCode.GetValueOrDefault("ENTERPRISE", fallbackPlanId);
            int standardId = plansByCode.GetValueOrDefault("STANDARD", fallbackPlanId);
            int basicId = plansByCode.GetValueOrDefault("BASIC", fallbackPlanId);

            var existingSubTenants = masterDb.TenantSubscriptions
                .Select(s => s.TenantCode)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var companies = masterDb.Companies.AsNoTracking().ToList();
            bool addedAny = false;

            foreach (var company in companies)
            {
                if (existingSubTenants.Contains(company.CompanyCode))
                    continue;

                int defaultPlanId = company.CompanyCode.ToUpperInvariant() switch
                {
                    "TENANTA" => enterpriseId,
                    "TENANTB" => standardId,
                    _ => basicId
                };

                masterDb.TenantSubscriptions.Add(new TenantSubscription
                {
                    TenantCode = company.CompanyCode,
                    SubscriptionPlanId = defaultPlanId,
                    Status = "Active",
                    StartDate = DateTime.UtcNow.Date,
                    EndDate = DateTime.UtcNow.Date.AddYears(1),
                    UpdatedAt = DateTime.UtcNow,
                    UpdatedBy = "System"
                });
                addedAny = true;
            }

            if (addedAny)
                masterDb.SaveChanges();
        }

        private static void EnsureExtendedSchemaAndBackfill(TenantCrmDbContext db, string tenant)
        {
            const string schemaSql = @"
IF OBJECT_ID(N'[dbo].[StoreBranches]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[StoreBranches] (
        [StoreBranchId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [BranchCode] NVARCHAR(20) NOT NULL,
        [BranchName] NVARCHAR(150) NOT NULL,
        [Address] NVARCHAR(300) NOT NULL,
        [ContactNumber] NVARCHAR(30) NOT NULL DEFAULT N'',
        [BranchManagerName] NVARCHAR(150) NOT NULL DEFAULT N'',
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [SyncId] UNIQUEIDENTIFIER NOT NULL,
        [UpdatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        [IsSynced] BIT NOT NULL DEFAULT 0,
        CONSTRAINT [UQ_StoreBranches_BranchCode] UNIQUE ([BranchCode])
    );
END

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
IF COL_LENGTH('dbo.Promotions', 'ReasonForCreation') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [ReasonForCreation] NVARCHAR(1000) NOT NULL DEFAULT N'';
IF COL_LENGTH('dbo.Promotions', 'SupportingEvidence') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [SupportingEvidence] NVARCHAR(2000) NOT NULL DEFAULT N'';
IF COL_LENGTH('dbo.Promotions', 'StrategicObjective') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [StrategicObjective] NVARCHAR(1000) NOT NULL DEFAULT N'';
IF COL_LENGTH('dbo.Customers', 'EmailConsent') IS NULL
    ALTER TABLE [dbo].[Customers] ADD [EmailConsent] BIT NOT NULL CONSTRAINT [DF_Customers_EmailConsent] DEFAULT 0;
IF COL_LENGTH('dbo.Customers', 'UnsubscribedAt') IS NULL
    ALTER TABLE [dbo].[Customers] ADD [UnsubscribedAt] DATETIME2 NULL;

IF OBJECT_ID(N'[dbo].[EmailCampaigns]', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[EmailCampaigns] (
        [EmailCampaignId] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [CampaignName] NVARCHAR(200) NOT NULL,
        [Subject] NVARCHAR(200) NOT NULL,
        [TemplateKey] NVARCHAR(100) NOT NULL DEFAULT N'',
        [BodyHtml] NVARCHAR(MAX) NOT NULL,
        [PromotionId] INT NULL,
        [TargetSegment] NVARCHAR(50) NOT NULL DEFAULT N'All',
        [Status] NVARCHAR(30) NOT NULL DEFAULT N'Draft',
        [ScheduledAt] DATETIME2 NULL,
        [SentAt] DATETIME2 NULL,
        [TargetedCount] INT NOT NULL DEFAULT 0,
        [SentCount] INT NOT NULL DEFAULT 0,
        [DeliveredCount] INT NOT NULL DEFAULT 0,
        [OpenedCount] INT NOT NULL DEFAULT 0,
        [ClickedCount] INT NOT NULL DEFAULT 0,
        [BouncedCount] INT NOT NULL DEFAULT 0,
        [CreatedBy] NVARCHAR(100) NOT NULL DEFAULT N'System',
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
    CREATE INDEX [IX_EmailCampaigns_Status_ScheduledAt] ON [dbo].[EmailCampaigns]([Status], [ScheduledAt]);
END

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