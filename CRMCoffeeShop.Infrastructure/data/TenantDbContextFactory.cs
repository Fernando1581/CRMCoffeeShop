using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;

namespace CRMCoffeeShop.infrastructure.data
{
    public interface ITenantContextProvider
    {
        string CurrentTenant { get; set; }
        string CurrentActor { get; set; }
        string CurrentRole { get; set; }
        bool IsAuthenticated { get; set; }

        TenantCrmDbContext CreateActiveDbContext(string? tenantOverride = null);
        TenantCrmDbContext CreateLocalSqlDbContext(string? tenantOverride = null);
        TenantCrmDbContext CreateMonsterAspDbContext(string? tenantOverride = null);

        TenantCrmDbContext CreateLocalDbContext(string? tenantOverride = null);
        TenantCrmDbContext CreateCloudDbContext(string? tenantOverride = null);
    }

    public class TenantContextProvider : ITenantContextProvider
    {
        private readonly IConfiguration _config;

        public string CurrentTenant { get; set; } = string.Empty;
        public string CurrentActor { get; set; } = "System";
        public string CurrentRole { get; set; } = string.Empty;
        public bool IsAuthenticated { get; set; } = false;

        public TenantContextProvider(IConfiguration config)
        {
            _config = config;
        }

        public static string NormalizeTenant(string? tenant)
        {
            if (string.IsNullOrWhiteSpace(tenant))
                throw new UnauthorizedAccessException("Tenant assignment is missing.");

            return tenant.Replace(" ", "").Trim().ToUpperInvariant() switch
            {
                "TENANTA" => "TenantA",
                "TENANTB" => "TenantB",
                "TENANTC" => "TenantC",
                _ => throw new UnauthorizedAccessException($"Unrecognized tenant '{tenant}'.")
            };
        }

        public TenantCrmDbContext CreateActiveDbContext(string? tenantOverride = null)
        {
            var mode = _config["DatabaseSettings:ActiveMode"] ?? "Local";
            return mode.Equals("Cloud", StringComparison.OrdinalIgnoreCase)
                ? CreateMonsterAspDbContext(tenantOverride)
                : CreateLocalSqlDbContext(tenantOverride);
        }

        public TenantCrmDbContext CreateLocalSqlDbContext(string? tenantOverride = null)
        {
            var tenant = NormalizeTenant(tenantOverride ?? CurrentTenant);
            var connStr = _config.GetConnectionString($"Local_{tenant}");
            if (string.IsNullOrWhiteSpace(connStr))
                throw new InvalidOperationException($"Connection string 'Local_{tenant}' is not configured.");

            var options = new DbContextOptionsBuilder<TenantCrmDbContext>()
                .UseSqlServer(connStr)
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .Options;
            return new TenantCrmDbContext(options);
        }

        public TenantCrmDbContext CreateMonsterAspDbContext(string? tenantOverride = null)
        {
            var tenant = NormalizeTenant(tenantOverride ?? CurrentTenant);
            var connStr = _config[$"CloudBackupConnections:{tenant}"]
                          ?? _config.GetConnectionString($"MonsterAsp_{tenant}");

            if (string.IsNullOrWhiteSpace(connStr))
                throw new InvalidOperationException($"MonsterASP connection string 'CloudBackupConnections:{tenant}' is missing in configuration.");

            var options = new DbContextOptionsBuilder<TenantCrmDbContext>()
                .UseSqlServer(connStr, sqlOptions =>
                {
                    sqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null);
                })
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .Options;
            return new TenantCrmDbContext(options);
        }

        public TenantCrmDbContext CreateLocalDbContext(string? tenantOverride = null) =>
            CreateActiveDbContext(tenantOverride);

        public TenantCrmDbContext CreateCloudDbContext(string? tenantOverride = null) =>
            CreateMonsterAspDbContext(tenantOverride);
    }
}