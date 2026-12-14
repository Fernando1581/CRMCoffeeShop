using System;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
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
    }

    public class TenantContextProvider : ITenantContextProvider
    {
        private static readonly Regex ValidTenantPattern = new(@"^[A-Za-z0-9_-]{1,50}$", RegexOptions.Compiled);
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

            var compact = tenant.Replace(" ", "").Trim();
            if (compact.Equals("ALL", StringComparison.OrdinalIgnoreCase) || !ValidTenantPattern.IsMatch(compact))
                throw new UnauthorizedAccessException($"Invalid tenant identifier '{tenant}'.");

            return compact.ToUpperInvariant() switch
            {
                "TENANTA" => "TenantA",
                "TENANTB" => "TenantB",
                "TENANTC" => "TenantC",
                _ => compact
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
            {
                var template = _config.GetConnectionString("Local_TenantA")
                               ?? _config.GetConnectionString("MasterLocal")
                               ?? "Server=(localdb)\\MSSQLLocalDB;Database=KopiCo_Master;Trusted_Connection=True;TrustServerCertificate=True;";

                var builder = new SqlConnectionStringBuilder(template)
                {
                    InitialCatalog = $"KopiCo_{tenant}"
                };
                connStr = builder.ConnectionString;
            }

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
    }
}