using System;
using CRMCoffeeShop.domain.entities;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.infrastructure.data
{
    public class TenantCrmDbContext : DbContext
    {
        public TenantCrmDbContext(DbContextOptions<TenantCrmDbContext> options) : base(options) { }

        // --- Core CRM ---
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<CustomerSupport> CustomerSupports => Set<CustomerSupport>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        // --- Catalog & Sales ---
        public DbSet<Product> Products => Set<Product>();
        public DbSet<Promotion> Promotions => Set<Promotion>();
        public DbSet<Purchase> Purchases => Set<Purchase>();
        public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
        public DbSet<Payment> Payments => Set<Payment>();

        // --- Facilities ---
        public DbSet<FunctionRoom> FunctionRooms => Set<FunctionRoom>();
        public DbSet<StoreBranch> StoreBranches => Set<StoreBranch>();

        // --- Analytics ---
        public DbSet<BiActionRecord> BiActionRecords => Set<BiActionRecord>();

        // --- Retention & Loyalty ---
        public DbSet<LoyaltyReward> LoyaltyRewards => Set<LoyaltyReward>();
        public DbSet<RewardRedemption> RewardRedemptions => Set<RewardRedemption>();
        public DbSet<PromotionAssignment> PromotionAssignments => Set<PromotionAssignment>();
        public DbSet<EmailCampaign> EmailCampaigns => Set<EmailCampaign>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 1) SyncId default
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                var syncIdProp = entityType.FindProperty("SyncId");
                if (syncIdProp is not null && syncIdProp.ClrType == typeof(Guid))
                {
                    syncIdProp.SetDefaultValueSql("NEWID()");
                }
            }

            // 2) Customer
            modelBuilder.Entity<Customer>(e =>
            {
                e.HasKey(x => x.CustomerId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.EmailAddress);
            });

            // 3) CustomerSupport
            modelBuilder.Entity<CustomerSupport>(e =>
            {
                e.HasKey(x => x.CustomerSupportId);
                e.HasIndex(x => x.SyncId).IsUnique();
            });

            // 4) AuditLog
            modelBuilder.Entity<AuditLog>(e =>
            {
                e.HasKey(x => x.AuditLogId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.PerformedAt);
                e.Property(x => x.Action).IsRequired().HasMaxLength(30);
                e.Property(x => x.EntityType).IsRequired().HasMaxLength(50);
                e.Property(x => x.EntityName).IsRequired().HasMaxLength(200);
                e.Property(x => x.PerformedBy).IsRequired().HasMaxLength(100);
                e.Property(x => x.Reason).IsRequired().HasMaxLength(500);
                e.Property(x => x.ActorRole).IsRequired();
                e.Property(x => x.TenantCode).IsRequired();
            });

            // 5) Product
            modelBuilder.Entity<Product>(e =>
            {
                e.HasKey(x => x.ProductId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.ProductCode).IsUnique().HasFilter("[IsArchived] = 0");
                e.Property(x => x.ProductCode).IsRequired().HasMaxLength(50);
                e.Property(x => x.ProductName).IsRequired().HasMaxLength(200);
                e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            });

            // 6) Promotion
            modelBuilder.Entity<Promotion>(e =>
            {
                e.HasKey(x => x.PromotionId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.Property(x => x.DiscountPercent).HasPrecision(18, 2);
                e.Property(x => x.ReasonForCreation).HasMaxLength(1000);
                e.Property(x => x.SupportingEvidence).HasMaxLength(2000);
                e.Property(x => x.StrategicObjective).HasMaxLength(1000);
            });

            modelBuilder.Entity<EmailCampaign>(e =>
            {
                e.HasKey(x => x.EmailCampaignId);
                e.Property(x => x.CampaignName).IsRequired().HasMaxLength(200);
                e.Property(x => x.Subject).IsRequired().HasMaxLength(200);
                e.Property(x => x.TemplateKey).HasMaxLength(100);
                e.Property(x => x.TargetSegment).IsRequired().HasMaxLength(50);
                e.Property(x => x.Status).IsRequired().HasMaxLength(30);
                e.Property(x => x.CreatedBy).IsRequired().HasMaxLength(100);
                e.HasIndex(x => new { x.Status, x.ScheduledAt });
            });

            // 7) Purchase
            modelBuilder.Entity<Purchase>(e =>
            {
                e.HasKey(x => x.PurchaseId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.CustomerId);
                e.Property(x => x.TotalAmount).HasPrecision(18, 2);
                e.HasOne(x => x.Customer).WithMany(c => c.Purchases).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
            });

            // 8) PurchaseItem
            modelBuilder.Entity<PurchaseItem>(e =>
            {
                e.HasKey(x => x.PurchaseItemId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.PurchaseId);
                e.HasIndex(x => x.ProductId);
                e.Property(x => x.UnitPrice).HasPrecision(18, 2);
                e.Property(x => x.SubTotal).HasPrecision(18, 2);
                e.HasOne(x => x.Purchase).WithMany(p => p.PurchaseItems).HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            });

            // 9) Payment
            modelBuilder.Entity<Payment>(e =>
            {
                e.HasKey(x => x.PaymentId);
                e.HasIndex(x => x.SyncId).IsUnique();
                e.HasIndex(x => x.TransactionId).IsUnique();
                e.HasIndex(x => x.CustomerId);
                e.HasIndex(x => x.PurchaseId);
                e.Property(x => x.TransactionId).IsRequired().HasMaxLength(60);
                e.Property(x => x.AmountPaid).HasPrecision(18, 2);
                e.Property(x => x.PaymentMethod).IsRequired().HasMaxLength(50);
                e.Property(x => x.Status).IsRequired().HasMaxLength(30);
                e.Property(x => x.Notes).HasMaxLength(500);
                e.Property(x => x.RecordedBy).IsRequired().HasMaxLength(100);
                e.Property(x => x.LastModifiedBy).HasMaxLength(100);
                e.Property(x => x.LastActionReason).HasMaxLength(500);
                e.HasOne(x => x.Customer).WithMany(c => c.Payments).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Purchase).WithMany(p => p.Payments).HasForeignKey(x => x.PurchaseId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<StoreBranch>(e =>
            {
                e.HasKey(x => x.StoreBranchId);
                e.HasIndex(x => x.BranchCode).IsUnique();
                e.Property(x => x.BranchCode).IsRequired().HasMaxLength(20);
                e.Property(x => x.BranchName).IsRequired().HasMaxLength(150);
                e.Property(x => x.Address).IsRequired().HasMaxLength(300);
                e.Property(x => x.ContactNumber).HasMaxLength(30);
                e.Property(x => x.BranchManagerName).HasMaxLength(150);
            });

            // 10) FunctionRoom
            modelBuilder.Entity<FunctionRoom>(e =>
            {
                e.HasKey(x => x.FunctionRoomId);
                e.HasIndex(x => x.SyncId).IsUnique();
            });
        }
    }
}