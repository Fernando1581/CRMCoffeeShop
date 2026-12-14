using Microsoft.EntityFrameworkCore;
using CRMCoffeeShop.domain.entities;

namespace CRMCoffeeShop.infrastructure.data
{
    public class MasterCrmDBContext : DbContext
    {
        private const string FallbackLocalMasterConnection =
            "Server=(localdb)\\MSSQLLocalDB;Database=KopiCo_Master;Trusted_Connection=True;TrustServerCertificate=True;";

        public MasterCrmDBContext() { }

        public MasterCrmDBContext(DbContextOptions<MasterCrmDBContext> options)
            : base(options)
        {
        }

        public DbSet<Company> Companies { get; set; } = null!;
        public DbSet<CompanyDatabase> CompanyDatabases { get; set; } = null!;
        public DbSet<AppUser> AppUsers { get; set; } = null!;
        public DbSet<SystemSetting> SystemSettings { get; set; } = null!;
        public DbSet<AuditLog> AuditLogs { get; set; } = null!;

        public DbSet<SubscriptionPlan> SubscriptionPlans { get; set; } = null!;
        public DbSet<SubscriptionPlanFeature> SubscriptionPlanFeatures { get; set; } = null!;
        public DbSet<TenantSubscription> TenantSubscriptions { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                optionsBuilder.UseSqlServer(FallbackLocalMasterConnection);
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Company>(entity =>
            {
                entity.HasKey(e => e.CompanyId);
                entity.HasIndex(e => e.CompanyCode).IsUnique();
                entity.Property(e => e.CompanyCode).HasMaxLength(50).IsRequired();
                entity.Property(e => e.CompanyName).HasMaxLength(150).IsRequired();
            });

            modelBuilder.Entity<AppUser>(entity =>
            {
                entity.HasKey(e => e.AppUserId);
                entity.HasIndex(e => e.Username).IsUnique();
                entity.Property(e => e.Username).HasMaxLength(100).IsRequired();
                entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
                entity.Property(e => e.Role).HasMaxLength(50).IsRequired();
                entity.Property(e => e.TenantCode).HasMaxLength(50).IsRequired(false);
            });

            modelBuilder.Entity<SystemSetting>(entity =>
            {
                entity.HasKey(e => e.SystemSettingId);
                entity.HasIndex(e => e.SettingKey).IsUnique();
                entity.Property(e => e.SettingKey).HasMaxLength(100).IsRequired();
            });

            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasKey(e => e.AuditLogId);
                entity.Property(e => e.TenantCode).HasMaxLength(50).IsRequired(false);
            });

            modelBuilder.Entity<SubscriptionPlan>(entity =>
            {
                entity.HasKey(e => e.SubscriptionPlanId);
                entity.HasIndex(e => e.PlanCode).IsUnique();
                entity.Property(e => e.PlanCode).HasMaxLength(50).IsRequired();
                entity.Property(e => e.PlanName).HasMaxLength(120).IsRequired();
                entity.Property(e => e.Description).HasMaxLength(500);
                entity.Property(e => e.MonthlyPrice).HasPrecision(18, 2);
            });

            modelBuilder.Entity<SubscriptionPlanFeature>(entity =>
            {
                entity.HasKey(e => e.SubscriptionPlanFeatureId);
                entity.HasIndex(e => new { e.SubscriptionPlanId, e.FeatureKey }).IsUnique();
                entity.Property(e => e.FeatureKey).HasMaxLength(60).IsRequired();
                entity.HasOne(e => e.SubscriptionPlan)
                      .WithMany(p => p.Features)
                      .HasForeignKey(e => e.SubscriptionPlanId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TenantSubscription>(entity =>
            {
                entity.HasKey(e => e.TenantSubscriptionId);
                entity.HasIndex(e => e.TenantCode).IsUnique();
                entity.Property(e => e.TenantCode).HasMaxLength(50).IsRequired();
                entity.Property(e => e.Status).HasMaxLength(30).IsRequired();
                entity.Property(e => e.UpdatedBy).HasMaxLength(100).IsRequired();
                entity.HasOne(e => e.SubscriptionPlan)
                      .WithMany(p => p.TenantSubscriptions)
                      .HasForeignKey(e => e.SubscriptionPlanId)
                      .OnDelete(DeleteBehavior.Restrict);
            });
        }
    }
}