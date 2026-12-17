using System;
using System.Linq;
using CRMCoffeeShop.api.Security;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.infrastructure.data;
using CRMCoffeeShop.infrastructure.security;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var masterConn = builder.Configuration.GetConnectionString("MasterLocal")
                 ?? builder.Configuration.GetConnectionString("MasterConnection")
                 ?? "Server=(localdb)\\MSSQLLocalDB;Database=KopiCo_Master;Trusted_Connection=True;TrustServerCertificate=True;";

builder.Services.AddDbContext<MasterCrmDBContext>(options =>
    options.UseSqlServer(masterConn));

builder.Services.AddSingleton<SessionTokenService>();
builder.Services.AddScoped<ITenantContextProvider, TenantContextProvider>();

// System, Subscription & Admin Services
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISubscriptionService, SubscriptionService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IBranchService, BranchService>();
builder.Services.AddScoped<ISystemSettingsService, SystemSettingsService>();
builder.Services.AddScoped<IFunctionRoomService, FunctionRoomService>();

// Core Domain & BI Services
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IPurchaseService, PurchaseService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<ISupportTicketService, CustomerSupportService>();
builder.Services.AddScoped<IBiAnalyticsService, BiAnalyticsService>();
builder.Services.AddMemoryCache();
builder.Services.Configure<BiAiAnalysisOptions>(builder.Configuration.GetSection("AiAnalysis"));
builder.Services.AddHttpClient<IBiAiAnalysisService, BiAiAnalysisService>();
builder.Services.AddScoped<ICustomerSegmentationService, CustomerSegmentationService>();
builder.Services.AddScoped<IRetentionService, RetentionService>();
builder.Services.AddScoped<IReportsService, ReportsService>();

// Email Campaign Services
builder.Services.AddScoped<IEmailCampaignService, EmailCampaignService>();
builder.Services.AddHostedService<EmailCampaignSchedulerBackgroundService>();

builder.Services.AddScoped<ICloudSyncService, CloudSyncService>();
builder.Services.AddHostedService<CloudBackupBackgroundService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var masterDb = scope.ServiceProvider.GetRequiredService<MasterCrmDBContext>();
    var tenantProvider = scope.ServiceProvider.GetRequiredService<ITenantContextProvider>();
    DatabaseInitializer.InitializeAll(masterDb, tenantProvider);
}

app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

    if (path.StartsWith("/auth/login") || path.StartsWith("/openapi") || path.StartsWith("/public/email/unsubscribe"))
    {
        await next();
        return;
    }

    var tokenSvc = context.RequestServices.GetRequiredService<SessionTokenService>();
    var authHeader = context.Request.Headers.Authorization.ToString();

    var token = authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
        ? authHeader["Bearer ".Length..].Trim()
        : null;

    var session = tokenSvc.ValidateToken(token);

    if (session is null)
    {
        context.Response.StatusCode = 401;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "Authentication required. Please log in."
        });
        return;
    }

    if ((path.StartsWith("/system") || path.StartsWith("/admin")) &&
        session.Role is not ("Super Admin" or "Admin"))
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsJsonAsync(new
        {
            message = "Access denied: Role does not have System/Admin privileges."
        });
        return;
    }

    var provider = context.RequestServices.GetRequiredService<ITenantContextProvider>();

    provider.IsAuthenticated = true;
    provider.CurrentActor = session.Username;
    provider.CurrentRole = session.Role;

    var requestedTenant = context.Request.Headers["X-Tenant-Code"].FirstOrDefault();

    if (session.Role == "Super Admin" &&
        !string.IsNullOrWhiteSpace(requestedTenant) &&
        requestedTenant != "ALL")
    {
        provider.CurrentTenant = requestedTenant;
    }
    else
    {
        provider.CurrentTenant =
            (string.IsNullOrWhiteSpace(session.TenantCode) || session.TenantCode == "ALL")
                ? "TenantA"
                : session.TenantCode;
    }

    if (session.Role != "Super Admin" && !path.StartsWith("/auth/subscription"))
    {
        var subscriptionService =
            context.RequestServices.GetRequiredService<ISubscriptionService>();

        var accessCheck =
            await subscriptionService.ValidateTenantAccessAsync(provider.CurrentTenant);

        if (!accessCheck.IsAllowed)
        {
            context.Response.StatusCode = 403;

            await context.Response.WriteAsJsonAsync(new
            {
                message = accessCheck.DenialReason ??
                          "Your organization's subscription is inactive or expired.",
                code = "SUBSCRIPTION_INACTIVE",
                status = accessCheck.Subscription?.EffectiveStatus ?? "Inactive"
            });

            return;
        }
    }

    await next();
});

app.MapControllers();
app.Run();