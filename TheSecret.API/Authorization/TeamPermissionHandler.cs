using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Mvc.Controllers;
using TheSecret.Services.Interfaces;

namespace TheSecret.API.Authorization;

// Unlisted controllers, including account and permission administration, stay Admin-only.
public sealed class TeamPermissionHandler(IPermissionService permissions) : AuthorizationHandler<RolesAuthorizationRequirement>
{
    public static string? PermissionFor(string controller, string method, string action)
    {
        var module = controller switch
        {
            "TodoTasks" => "tasks",
            "Products" or "ProductImages" or "ProductOptions" or "ProductVariants" or
            "ProductVideoUpload" or "VariantImageUpload" or "ProductEnhancedAdmin" or
            "BrandStories" or "AdminReviews" or "GiftBoxes" or "CakeDesigns" or "MediaImages" => "products",
            "Categories" or "SubCategories" or "ProductTypes" or "CatalogAttributes" => "categories",
            "AdminOrders" or "AdminReturns" or "AdminReturnPolicies" or "ProductReturnPolicy" or
            "AdminCakeRequests" or "AdminCustomGiftBoxes" => "orders",
            "AdminDeliveries" or "DeliveryStaff" or "AdminDeliverySettings" or "AdminBranchDeliveryPricing" => "deliveries",
            "AdminBranches" or "AdminProductBranches" => "branches",
            "Vendors" => "vendors",
            "AdminCustomers" or "CustomRequestCustomers" => "customers",
            "AdminPayments" => "payments",
            "AdminCoupons" => "coupons",
            "AdminMarketing" => "marketing",
            "AdminReports" or "AdminReportExports" or "AdminAnalytics" => "reports",
            "AdminDashboard" or "Notifications" => "dashboard",
            "AdminSettings" => "settings",
            "AiChat" => "chat",
            "ProductQuestions" => "support",
            _ => null
        };
        if (module is null) return null;
        var operation = method.ToUpperInvariant() switch
        {
            "GET" or "HEAD" => "view",
            "DELETE" => "delete",
            "PUT" or "PATCH" => "edit",
            "POST" when action.StartsWith("Delete", StringComparison.OrdinalIgnoreCase) => "delete",
            "POST" when action.StartsWith("Export", StringComparison.OrdinalIgnoreCase) => "view",
            "POST" when action.StartsWith("Verify", StringComparison.OrdinalIgnoreCase) ||
                        action.StartsWith("Confirm", StringComparison.OrdinalIgnoreCase) ||
                        action.StartsWith("Reject", StringComparison.OrdinalIgnoreCase) ||
                        action.StartsWith("Transfer", StringComparison.OrdinalIgnoreCase) ||
                        action.StartsWith("Upload", StringComparison.OrdinalIgnoreCase) => "edit",
            "POST" => "create",
            _ => null
        };
        return operation is null ? null : $"{module}.{operation}";
    }

    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, RolesAuthorizationRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true ||
            !(context.User.IsInRole("Staff") || context.User.IsInRole("BranchManager")) ||
            !requirement.AllowedRoles.SequenceEqual(new[] { "Admin" }) || context.Resource is not HttpContext http) return;
        var descriptor = http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (descriptor is null) return;
        var key = PermissionFor(descriptor.ControllerName, http.Request.Method, descriptor.ActionName);
        if (key is null) return;
        var explicitKey = http.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => data.Policy).FirstOrDefault(policy => policy is not null &&
                policy.StartsWith(key.Split('.')[0] + ".", StringComparison.Ordinal));
        key = explicitKey ?? key;
        var role = context.User.IsInRole("Staff") ? "Staff" : "BranchManager";
        if (await permissions.HasPermissionAsync(role, key)) context.Succeed(requirement);
    }
}
