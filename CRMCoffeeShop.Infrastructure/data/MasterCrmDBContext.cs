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
        }
    }
}