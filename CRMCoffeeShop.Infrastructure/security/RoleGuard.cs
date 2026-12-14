using CRMCoffeeShop.infrastructure.data;

namespace CRMCoffeeShop.infrastructure.security;

public static class RoleGuard
{
    public static void EnsureManagerOrAbove(ITenantContextProvider provider)
    {
        if (provider.CurrentRole is not ("Manager" or "Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Access denied: Manager, Admin, or Super Admin role required.");
    }

    public static void EnsureAdminOrAbove(ITenantContextProvider provider)
    {
        if (provider.CurrentRole is not ("Admin" or "Super Admin"))
            throw new UnauthorizedAccessException("Access denied: Admin or Super Admin role required.");
    }

    public static void EnsureSuperAdmin(ITenantContextProvider provider)
    {
        if (provider.CurrentRole != "Super Admin")
            throw new UnauthorizedAccessException("Access denied: Super Admin role required.");
    }
}