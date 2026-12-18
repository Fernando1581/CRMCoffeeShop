using CRMCoffeeShop.infrastructure.data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRMCoffeeShop.infrastructure.Migrations.TenantCrmDb;

[DbContext(typeof(TenantCrmDbContext))]
[Migration("20261218010000_AddEmailCampaignRecipientSelection")]
public partial class AddEmailCampaignRecipientSelection : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF COL_LENGTH(N'dbo.Purchases', N'PromotionId') IS NULL
    ALTER TABLE [dbo].[Purchases] ADD [PromotionId] INT NULL;

IF COL_LENGTH(N'dbo.Purchases', N'PromotionDiscount') IS NULL
    ALTER TABLE [dbo].[Purchases] ADD [PromotionDiscount] DECIMAL(18,2) NOT NULL CONSTRAINT [DF_Purchases_PromotionDiscount_EmailCampaignMigration] DEFAULT (0);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Purchases_Promotions_PromotionId')
    ALTER TABLE [dbo].[Purchases] ADD CONSTRAINT [FK_Purchases_Promotions_PromotionId]
        FOREIGN KEY ([PromotionId]) REFERENCES [dbo].[Promotions]([PromotionId]) ON DELETE NO ACTION;

IF COL_LENGTH(N'dbo.EmailCampaigns', N'FailedCount') IS NULL
    ALTER TABLE [dbo].[EmailCampaigns] ADD [FailedCount] INT NOT NULL CONSTRAINT [DF_EmailCampaigns_FailedCount] DEFAULT (0);

IF COL_LENGTH(N'dbo.EmailCampaigns', N'RecipientMode') IS NULL
    ALTER TABLE [dbo].[EmailCampaigns] ADD [RecipientMode] NVARCHAR(30) NOT NULL CONSTRAINT [DF_EmailCampaigns_RecipientMode] DEFAULT (N'Segment');

IF COL_LENGTH(N'dbo.EmailCampaigns', N'SelectedCustomerIdsJson') IS NULL
    ALTER TABLE [dbo].[EmailCampaigns] ADD [SelectedCustomerIdsJson] NVARCHAR(MAX) NOT NULL CONSTRAINT [DF_EmailCampaigns_SelectedCustomerIdsJson] DEFAULT (N'[]');

IF COL_LENGTH(N'dbo.Promotions', N'SourceKpi') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [SourceKpi] NVARCHAR(100) NOT NULL CONSTRAINT [DF_Promotions_SourceKpi_EmailCampaignMigration] DEFAULT (N'');

IF COL_LENGTH(N'dbo.Promotions', N'BiAnalysisDate') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [BiAnalysisDate] DATETIME2 NULL;

IF COL_LENGTH(N'dbo.Promotions', N'BiFromDate') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [BiFromDate] DATETIME2 NULL;

IF COL_LENGTH(N'dbo.Promotions', N'BiToDate') IS NULL
    ALTER TABLE [dbo].[Promotions] ADD [BiToDate] DATETIME2 NULL;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_Purchases_Promotions_PromotionId')
    ALTER TABLE [dbo].[Purchases] DROP CONSTRAINT [FK_Purchases_Promotions_PromotionId];

IF COL_LENGTH(N'dbo.Purchases', N'PromotionDiscount') IS NOT NULL
    ALTER TABLE [dbo].[Purchases] DROP COLUMN [PromotionDiscount];

IF COL_LENGTH(N'dbo.EmailCampaigns', N'FailedCount') IS NOT NULL
    ALTER TABLE [dbo].[EmailCampaigns] DROP COLUMN [FailedCount];

IF COL_LENGTH(N'dbo.EmailCampaigns', N'RecipientMode') IS NOT NULL
    ALTER TABLE [dbo].[EmailCampaigns] DROP COLUMN [RecipientMode];

IF COL_LENGTH(N'dbo.EmailCampaigns', N'SelectedCustomerIdsJson') IS NOT NULL
    ALTER TABLE [dbo].[EmailCampaigns] DROP COLUMN [SelectedCustomerIdsJson];

IF COL_LENGTH(N'dbo.Promotions', N'SourceKpi') IS NOT NULL
    ALTER TABLE [dbo].[Promotions] DROP COLUMN [SourceKpi];

IF COL_LENGTH(N'dbo.Promotions', N'BiAnalysisDate') IS NOT NULL
    ALTER TABLE [dbo].[Promotions] DROP COLUMN [BiAnalysisDate];

IF COL_LENGTH(N'dbo.Promotions', N'BiFromDate') IS NOT NULL
    ALTER TABLE [dbo].[Promotions] DROP COLUMN [BiFromDate];

IF COL_LENGTH(N'dbo.Promotions', N'BiToDate') IS NOT NULL
    ALTER TABLE [dbo].[Promotions] DROP COLUMN [BiToDate];
");
    }
}
