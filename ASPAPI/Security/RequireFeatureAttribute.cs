using System;
using System.Threading.Tasks;
using CRMCoffeeShop.api.Services;
using CRMCoffeeShop.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace CRMCoffeeShop.api.Security;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequireFeatureAttribute(string featureKey) : Attribute, IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var tenantProvider = context.HttpContext.RequestServices.GetRequiredService<ITenantContextProvider>();

        // Super Admin bypasses tenant subscription feature locks
        if (tenantProvider.CurrentRole == "Super Admin")
        {
            await next();
            return;
        }

        var subscriptionService = context.HttpContext.RequestServices.GetRequiredService<ISubscriptionService>();
        var check = await subscriptionService.ValidateTenantAccessAsync(tenantProvider.CurrentTenant, featureKey);

        if (!check.IsAllowed)
        {
            context.Result = new ObjectResult(new
            {
                message = check.DenialReason ?? $"Feature '{featureKey}' is not enabled on your subscription plan.",
                code = "FEATURE_NOT_SUBSCRIBED",
                requiredFeature = featureKey
            })
            {
                StatusCode = 403
            };
            return;
        }

        await next();
    }
}