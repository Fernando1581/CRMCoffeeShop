using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CRMCoffeeShop.infrastructure.Migrations.TenantCrmDb;

[DbContext(typeof(TenantCrmDbContext))]
[Migration("20261217010000_AddPromotionDiscountToPurchases")]
public sealed class AddPromotionDiscountToPurchases : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "PromotionId", table: "Purchases", type: "int", nullable: true);
        migrationBuilder.AddColumn<decimal>(name: "DiscountAmount", table: "Purchases", type: "decimal(18,2)", nullable: false, defaultValue: 0m);
        migrationBuilder.AddColumn<decimal>(name: "SubtotalBeforeDiscount", table: "Purchases", type: "decimal(18,2)", nullable: false, defaultValue: 0m);
        migrationBuilder.Sql("UPDATE Purchases SET SubtotalBeforeDiscount = TotalAmount WHERE SubtotalBeforeDiscount = 0");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "PromotionId", table: "Purchases");
        migrationBuilder.DropColumn(name: "DiscountAmount", table: "Purchases");
        migrationBuilder.DropColumn(name: "SubtotalBeforeDiscount", table: "Purchases");
    }
}
