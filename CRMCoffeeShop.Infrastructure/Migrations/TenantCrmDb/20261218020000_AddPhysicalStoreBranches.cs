using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using CRMCoffeeShop.infrastructure.data;

#nullable disable

namespace CRMCoffeeShop.infrastructure.Migrations.TenantCrmDb;

[DbContext(typeof(TenantCrmDbContext))]
[Migration("20261218020000_AddPhysicalStoreBranches")]
public partial class AddPhysicalStoreBranches : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "StoreBranches",
            columns: table => new
            {
                StoreBranchId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                BranchCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                BranchName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Address = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                ContactNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                BranchManagerName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_StoreBranches", x => x.StoreBranchId));
        migrationBuilder.CreateIndex(name: "IX_StoreBranches_BranchCode", table: "StoreBranches", column: "BranchCode", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "StoreBranches");
}
