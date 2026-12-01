using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

namespace TheSecret.API;

public static class ProductionHosting
{
    public static void AddProductionHosting(this WebApplicationBuilder builder)
    {
        var origins = builder.Configuration.GetSection("Hosting:AllowedOrigins").Get<string[]>() ?? [];
        if (!builder.Environment.IsDevelopment() && (origins.Length == 0 || origins.Any(origin => !ValidOrigin(origin))))
            throw new InvalidOperationException("Set Hosting:AllowedOrigins to exact HTTPS public frontend origins without trailing slashes. Use Hosting__AllowedOrigins__0, Hosting__AllowedOrigins__1, etc.");
        builder.Services.AddCors(options => options.AddPolicy("HostedFrontends", policy =>
        {
            if (origins.Length > 0) policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
        }));
        builder.Services.AddHttpsRedirection(options => options.HttpsPort = 443);
        if (!builder.Environment.IsDevelopment())
        {
            var keyPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
            Directory.CreateDirectory(keyPath);
            builder.Services.AddDataProtection().SetApplicationName("TheSecret.API").PersistKeysToFileSystem(new DirectoryInfo(keyPath));
            // The frontends proxy requests, so cookies can remain SameSite=Lax.
            builder.Services.PostConfigureAll<CookieAuthenticationOptions>(options =>
            {
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.Domain = null;
            });
        }
    }

    public static void UseProductionHosting(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) app.UseHsts();
        app.UseRouting();
        app.UseCors("HostedFrontends");
        app.Use(async (context, next) =>
        {
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            var origin = context.Request.Headers.Origin.ToString();
            var safe = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method);
            var allowed = app.Configuration.GetSection("Hosting:AllowedOrigins").Get<string[]>() ?? [];
            if (!app.Environment.IsDevelopment() && !safe && origin.Length > 0 &&
                !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase) &&
                !string.Equals(origin, $"{context.Request.Scheme}://{context.Request.Host}", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = 403; return;
            }
            await next();
        });
    }

    private static bool ValidOrigin(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.UserInfo.Length == 0 && uri.GetLeftPart(UriPartial.Authority) == value &&
        uri.Scheme == "https" && !uri.IsLoopback && !uri.Host.Contains('*');
}
