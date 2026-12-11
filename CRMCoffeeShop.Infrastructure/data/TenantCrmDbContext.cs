using CRMCoffeeShop.domain.entities;
using Microsoft.EntityFrameworkCore;

namespace CRMCoffeeShop.infrastructure.data
{
    public class TenantCrmDbContext : DbContext
    {
        public TenantCrmDbContext(DbContextOptions<TenantCrmDbContext> options) : base(options) { }

        public DbSet<Product> Products => Set<Product>();
        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Purchase> Purchases => Set<Purchase>();
        public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<CustomerSupport> CustomerSupports => Set<CustomerSupport>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<Promotion> Promotions => Set<Promotion>();
        public DbSet<PromotionAssignment> PromotionAssignments => Set<PromotionAssignment>();
        public DbSet<LoyaltyReward> LoyaltyRewards => Set<LoyaltyReward>();
        public DbSet<RewardRedemption> RewardRedemptions => Set<RewardRedemption>();
        public DbSet<BiActionRecord> BiActionRecords => Set<BiActionRecord>();
        public DbSet<FunctionRoom> FunctionRooms => Set<FunctionRoom>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Customer>(entity =>
            {
                entity.HasKey(x => x.CustomerId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.ArchiveReason).HasMaxLength(500);
            });

            modelBuilder.Entity<Product>(entity =>
            {
                entity.HasKey(x => x.ProductId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.ProductCode).HasMaxLength(50).IsRequired();
                entity.Property(x => x.ProductName).HasMaxLength(200).IsRequired();
                entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
                entity.Property(x => x.ArchiveReason).HasMaxLength(500);
                entity.HasIndex(x => x.ProductCode).IsUnique();
            });

            modelBuilder.Entity<Purchase>(entity =>
            {
                entity.HasKey(x => x.PurchaseId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.TotalAmount).HasPrecision(18, 2);
                entity.Property(x => x.ArchiveReason).HasMaxLength(500);
                entity.HasOne(x => x.Customer)
                      .WithMany(x => x.Purchases)
                      .HasForeignKey(x => x.CustomerId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PurchaseItem>(entity =>
            {
                entity.HasKey(x => x.PurchaseItemId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.UnitPrice).HasPrecision(18, 2);
                entity.Property(x => x.SubTotal).HasPrecision(18, 2);
                entity.HasOne(x => x.Purchase)
                      .WithMany(x => x.PurchaseItems)
                      .HasForeignKey(x => x.PurchaseId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Product)
                      .WithMany()
                      .HasForeignKey(x => x.ProductId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Payment>(entity =>
            {
                entity.HasKey(x => x.PaymentId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.HasIndex(x => x.TransactionId).IsUnique();
                entity.Property(x => x.TransactionId).HasMaxLength(60).IsRequired();
                entity.Property(x => x.AmountPaid).HasPrecision(18, 2);
                entity.Property(x => x.PaymentMethod).HasMaxLength(50).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
                entity.Property(x => x.Notes).HasMaxLength(500);
                entity.Property(x => x.RecordedBy).HasMaxLength(100).IsRequired();
                entity.Property(x => x.LastModifiedBy).HasMaxLength(100);
                entity.Property(x => x.LastActionReason).HasMaxLength(500);

                entity.HasOne(x => x.Purchase)
                      .WithMany(x => x.Payments)
                      .HasForeignKey(x => x.PurchaseId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Customer)
                      .WithMany(x => x.Payments)
                      .HasForeignKey(x => x.CustomerId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<CustomerSupport>(entity =>
            {
                entity.HasKey(x => x.CustomerSupportId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.ArchiveReason).HasMaxLength(500);
            });

            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(x => x.AuditLogId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
                entity.Property(x => x.EntityName).HasMaxLength(200).IsRequired();
                entity.Property(x => x.Action).HasMaxLength(30).IsRequired();
                entity.Property(x => x.Reason).HasMaxLength(500).IsRequired();
                entity.Property(x => x.PerformedBy).HasMaxLength(100).IsRequired();
                entity.HasIndex(x => x.PerformedAt);
            });

            modelBuilder.Entity<Promotion>(entity =>
            {
                entity.HasKey(x => x.PromotionId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.PromoName).HasMaxLength(200).IsRequired();
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.Property(x => x.DiscountDisplay).HasMaxLength(100);
                entity.Property(x => x.DiscountPercent).HasPrecision(18, 2);
                entity.Property(x => x.TargetSegment).HasMaxLength(50);
            });

            modelBuilder.Entity<PromotionAssignment>(entity =>
            {
                entity.HasKey(x => x.PromotionAssignmentId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.HasIndex(x => new { x.PromotionId, x.CustomerId }).IsUnique();
                entity.HasOne(x => x.Promotion)
                      .WithMany(x => x.Assignments)
                      .HasForeignKey(x => x.PromotionId)
                      .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(x => x.Customer)
                      .WithMany()
                      .HasForeignKey(x => x.CustomerId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<LoyaltyReward>(entity =>
            {
                entity.HasKey(x => x.LoyaltyRewardId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.RewardName).HasMaxLength(200).IsRequired();
                entity.Property(x => x.Description).HasMaxLength(500);
                entity.Property(x => x.RewardValueDisplay).HasMaxLength(100);
            });

            modelBuilder.Entity<RewardRedemption>(entity =>
            {
                entity.HasKey(x => x.RewardRedemptionId);
                entity.HasIndex(x => x.SyncId).IsUnique();
                entity.Property(x => x.RewardName).HasMaxLength(200).IsRequired();
                entity.Property(x => x.RedeemedBy).HasMaxLength(100);
                entity.HasOne(x => x.Customer)
                      .WithMany()
                      .HasForeignKey(x => x.CustomerId)
                      .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(x => x.LoyaltyReward)
                      .WithMany()
                      .HasForeignKey(x => x.LoyaltyRewardId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<BiActionRecord>(entity =>
            {
                entity.HasKey(x => x.BiActionRecordId);
                entity.HasIndex(x => x.ActionKey).IsUnique();
                entity.Property(x => x.ActionKey).HasMaxLength(100).IsRequired();
                entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
            });

            modelBuilder.Entity<FunctionRoom>(entity =>
            {
                entity.HasKey(x => x.FunctionRoomId);
                entity.HasIndex(x => x.SyncId).IsUnique();
            });
        }
    }
}