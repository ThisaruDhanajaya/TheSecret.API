
namespace TheSecret.Models.Configuration;

public static class PermissionCatalog
{
    public static readonly string[] Roles =
    {
        "Admin",
        "BranchManager",
        "Staff",
        "Vendor",
        "Customer"
    };

    public static readonly string[] Modules =
    {
        "dashboard",
        "products",
        "categories",
        "orders",
        "deliveries",
        "branches",
        "vendors",
        "customers",
        "payments",
        "coupons",
        "marketing",
        "reports",
        "tasks",
        "calendar",
        "chat",
        "support",
        "emails",
        "settings",
        "roles",
        "permissions"
    };

    public static readonly string[] Actions =
    {
        "view",
        "create",
        "edit",
        "delete"
    };

    public static readonly IReadOnlyList<string> All =
        Modules.SelectMany(module =>
            Actions.Select(action =>
                $"{module}.{action}"))
        .ToArray();

    public static bool IsValid(string key) =>
        All.Contains(key, StringComparer.Ordinal);
}
