using Microsoft.AspNetCore.Authentication.Cookies;

namespace TheSecret.API;

public static class CustomerSessionCookies
{
    public const string CustomerScheme = "CustomerCookies";

    // This chooses a session, never a role. Endpoint authorization still checks
    // the authenticated user's actual role and permissions.
    public static string Scheme(HttpRequest request) =>
        request.Headers["X-Session-Scope"] == "Customer"
            ? CustomerScheme
            : CookieAuthenticationDefaults.AuthenticationScheme;
}
