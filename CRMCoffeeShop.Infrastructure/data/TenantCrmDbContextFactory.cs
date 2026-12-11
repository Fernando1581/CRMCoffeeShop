using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CRMCoffeeShop.infrastructure.data
{
    public class TenantCrmDbContextFactory : IDesignTimeDbContextFactory<TenantCrmDbContext>
    {
        public TenantCrmDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<TenantCrmDbContext>();
            optionsBuilder.UseSqlServer(
                "Server=(localdb)\\MSSQLLocalDB;Database=KopiCo_TenantA;Trusted_Connection=True;TrustServerCertificate=True;");

            return new TenantCrmDbContext(optionsBuilder.Options);
        }
    }
}