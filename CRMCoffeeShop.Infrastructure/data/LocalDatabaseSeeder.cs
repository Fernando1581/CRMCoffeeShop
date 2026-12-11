using System;
using System.Linq;
using CRMCoffeeShop.domain.entities;

namespace CRMCoffeeShop.infrastructure.data
{
    public static class LocalDatabaseSeeder
    {
        public static void InitializeAllDatabases(MasterCrmDBContext masterDb, ITenantContextProvider tenantProvider)
        {
            masterDb.Database.EnsureCreated();

            if (!masterDb.Companies.Any())
            {
                masterDb.Companies.AddRange(
                    new Company { CompanyCode = "TenantA", CompanyName = "Kopi & Co - Downtown Flagship (Tenant A)", IsActive = true },
                    new Company { CompanyCode = "TenantB", CompanyName = "Kopi & Co - Uptown Roastery (Tenant B)", IsActive = true },
                    new Company { CompanyCode = "TenantC", CompanyName = "Kopi & Co - Seaside Express (Tenant C)", IsActive = true }
                );
                masterDb.SaveChanges();

                foreach (var comp in masterDb.Companies.ToList())
                {
                    masterDb.CompanyDatabases.Add(new CompanyDatabase
                    {
                        CompanyId = comp.CompanyId,
                        ServerName = "LocalSQLite + CloudSqlBackup",
                        DatabaseName = $"{comp.CompanyCode}_Local.db",
                        IsActive = true
                    });
                }
                masterDb.SaveChanges();
            }

            if (!masterDb.AppUsers.Any())
            {
                masterDb.AppUsers.AddRange(
                    new AppUser { Username = "superadmin", FullName = "System Owner", Role = "Super Admin", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "admin_a", FullName = "Branch Admin A", Role = "Admin", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "manager_a", FullName = "Store Manager A", Role = "Manager", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "staff_a", FullName = "Barista Staff A", Role = "Staff", TenantCode = "TenantA", IsActive = true },
                    new AppUser { Username = "manager_b", FullName = "Store Manager B", Role = "Manager", TenantCode = "TenantB", IsActive = true },
                    new AppUser { Username = "manager_c", FullName = "Store Manager C", Role = "Manager", TenantCode = "TenantC", IsActive = true }
                );
                masterDb.SaveChanges();
            }

            if (!masterDb.SystemSettings.Any())
            {
                masterDb.SystemSettings.AddRange(
                    new SystemSetting { SettingKey = "InactiveDaysThreshold", SettingValue = "30", Description = "Days without purchase before customer is classified as Inactive/At-Risk" },
                    new SystemSetting { SettingKey = "RepeatPurchaseMinCount", SettingValue = "3", Description = "Minimum purchases to classify customer as Active & Repeat" },
                    new SystemSetting { SettingKey = "PointsPerCurrencyUnit", SettingValue = "10", Description = "Loyalty points earned per $10 spent" },
                    new SystemSetting { SettingKey = "AutoSyncIntervalSeconds", SettingValue = "60", Description = "Background cloud synchronization interval when online" }
                );
                masterDb.SaveChanges();
            }

            string[] tenants = { "TenantA", "TenantB", "TenantC" };
            foreach (var tenant in tenants)
            {
                using var db = tenantProvider.CreateLocalDbContext(tenant);
                if (!db.Products.Any())
                {
                    var p1 = new Product { ProductCode = $"{tenant}-ESP01", ProductName = "Caramel Macchiato", Category = "Espresso", UnitPrice = 4.75m, IsActive = true };
                    var p2 = new Product { ProductCode = $"{tenant}-CLD02", ProductName = "Vanilla Sweet Cream Cold Brew", Category = "Cold Brew", UnitPrice = 4.50m, IsActive = true };
                    var p3 = new Product { ProductCode = $"{tenant}-MTC03", ProductName = "Ceremonial Matcha Latte", Category = "Tea & Matcha", UnitPrice = 5.25m, IsActive = true };
                    var p4 = new Product { ProductCode = $"{tenant}-PST04", ProductName = "Butter Croissant", Category = "Pastry", UnitPrice = 3.50m, IsActive = true };
                    var p5 = new Product { ProductCode = $"{tenant}-ESP05", ProductName = "Spanish Latte", Category = "Espresso", UnitPrice = 4.95m, IsActive = true };
                    db.Products.AddRange(p1, p2, p3, p4, p5);
                    db.SaveChanges();

                    var c1 = new Customer { FirstName = "Maria", LastName = "Santos", EmailAddress = $"maria.{tenant.ToLower()}@email.com", LoyaltyPoints = 45, CreatedAt = DateTime.UtcNow.AddDays(-60) };
                    var c2 = new Customer { FirstName = "Liam", LastName = "Reyes", EmailAddress = $"liam.{tenant.ToLower()}@email.com", LoyaltyPoints = 30, CreatedAt = DateTime.UtcNow.AddDays(-45) };
                    var c3 = new Customer { FirstName = "Elena", LastName = "Cruz", EmailAddress = $"elena.{tenant.ToLower()}@email.com", LoyaltyPoints = 15, CreatedAt = DateTime.UtcNow.AddDays(-50) };
                    var c4 = new Customer { FirstName = "Noah", LastName = "Tan", EmailAddress = $"noah.{tenant.ToLower()}@email.com", LoyaltyPoints = 10, CreatedAt = DateTime.UtcNow.AddDays(-10) };
                    db.Customers.AddRange(c1, c2, c3, c4);
                    db.SaveChanges();

                    var seededPurchases = new[]
                    {
                        new Purchase { CustomerId = c1.CustomerId, PaymentMethod = "Cash", PurchaseDate = DateTime.UtcNow.AddDays(-12), TotalAmount = 9.50m, PointsEarned = 9, PurchaseItems = { new PurchaseItem { ProductId = p1.ProductId, ProductName = p1.ProductName, Quantity = 2, UnitPrice = 4.75m, SubTotal = 9.50m } } },
                        new Purchase { CustomerId = c1.CustomerId, PaymentMethod = "GCash", PurchaseDate = DateTime.UtcNow.AddDays(-5), TotalAmount = 8.25m, PointsEarned = 8, PurchaseItems = { new PurchaseItem { ProductId = p1.ProductId, ProductName = p1.ProductName, Quantity = 1, UnitPrice = 4.75m, SubTotal = 4.75m }, new PurchaseItem { ProductId = p4.ProductId, ProductName = p4.ProductName, Quantity = 1, UnitPrice = 3.50m, SubTotal = 3.50m } } },
                        new Purchase { CustomerId = c1.CustomerId, PaymentMethod = "Card", PurchaseDate = DateTime.UtcNow.AddHours(-3), TotalAmount = 5.25m, PointsEarned = 5, PurchaseItems = { new PurchaseItem { ProductId = p3.ProductId, ProductName = p3.ProductName, Quantity = 1, UnitPrice = 5.25m, SubTotal = 5.25m } } },
                        new Purchase { CustomerId = c2.CustomerId, PaymentMethod = "Maya", PurchaseDate = DateTime.UtcNow.AddDays(-8), TotalAmount = 9.00m, PointsEarned = 9, PurchaseItems = { new PurchaseItem { ProductId = p2.ProductId, ProductName = p2.ProductName, Quantity = 2, UnitPrice = 4.50m, SubTotal = 9.00m } } },
                        new Purchase { CustomerId = c2.CustomerId, PaymentMethod = "Cash", PurchaseDate = DateTime.UtcNow.AddDays(-2), TotalAmount = 9.90m, PointsEarned = 9, PurchaseItems = { new PurchaseItem { ProductId = p5.ProductId, ProductName = p5.ProductName, Quantity = 2, UnitPrice = 4.95m, SubTotal = 9.90m } } },
                        new Purchase { CustomerId = c2.CustomerId, PaymentMethod = "GCash", PurchaseDate = DateTime.UtcNow.AddHours(-1), TotalAmount = 4.50m, PointsEarned = 4, PurchaseItems = { new PurchaseItem { ProductId = p2.ProductId, ProductName = p2.ProductName, Quantity = 1, UnitPrice = 4.50m, SubTotal = 4.50m } } },
                        new Purchase { CustomerId = c3.CustomerId, PaymentMethod = "Cash", PurchaseDate = DateTime.UtcNow.AddDays(-42), TotalAmount = 10.50m, PointsEarned = 10, PurchaseItems = { new PurchaseItem { ProductId = p3.ProductId, ProductName = p3.ProductName, Quantity = 2, UnitPrice = 5.25m, SubTotal = 10.50m } } }
                    };

                    db.Purchases.AddRange(seededPurchases);
                    db.SaveChanges();

                    foreach (var p in seededPurchases)
                    {
                        db.Payments.Add(new Payment
                        {
                            TransactionId = $"TXN-{tenant.ToUpperInvariant()}-{p.PurchaseDate:yyyyMMdd}-{p.PurchaseId:D4}",
                            PurchaseId = p.PurchaseId,
                            CustomerId = p.CustomerId,
                            AmountPaid = p.TotalAmount,
                            PaymentMethod = p.PaymentMethod,
                            PaymentDate = p.PurchaseDate,
                            Status = "Completed",
                            RecordedBy = "System"
                        });
                    }

                    db.CustomerSupports.AddRange(
                        new CustomerSupport { CustomerName = c1.FullName, Type = "Feedback", Message = "Love the new Ceremonial Matcha Latte!", Status = "Resolved", CreatedAt = DateTime.UtcNow.AddDays(-4), ResolvedAt = DateTime.UtcNow.AddDays(-3) },
                        new CustomerSupport { CustomerName = c3.FullName, Type = "Complaint", Message = "Long queue during morning rush hour.", Status = "Pending", CreatedAt = DateTime.UtcNow.AddDays(-1) },
                        new CustomerSupport { CustomerName = c4.FullName, Type = "Inquiry", Message = "Do you offer oat milk substitutes?", Status = "Pending", CreatedAt = DateTime.UtcNow.AddHours(-5) }
                    );

                    db.Promotions.AddRange(
                        new Promotion { PromoName = "Morning Rush 15% Off", DiscountDisplay = "15% OFF", DiscountPercent = 15m, IsActive = true },
                        new Promotion { PromoName = "Loyalty Free Pastry", DiscountDisplay = "100% Pastry", DiscountPercent = 100m, IsActive = true }
                    );

                    db.FunctionRooms.AddRange(
                        new FunctionRoom { RoomName = "Roastery Boardroom A", Capacity = 12, Status = "Available" },
                        new FunctionRoom { RoomName = "Co-Working Lounge B", Capacity = 25, Status = "Occupied" }
                    );

                    db.SaveChanges();
                }
            }
        }
    }
}