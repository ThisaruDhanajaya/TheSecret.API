using TheSecret.API;
using System.Threading.RateLimiting;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using TheSecret.Models.Configuration;
using TheSecret.Services.Interfaces;
using TheSecret.Data.Context;
using TheSecret.Models.Entities;
using TheSecret.Services.Implementations;





var builder = WebApplication.CreateBuilder(args);

// Uploads may create wwwroot for the first time after the application starts.
// Register a real provider up front so those files are served immediately.
var mediaRoot = builder.Environment.WebRootPath ?? Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(mediaRoot);
builder.Environment.WebRootPath = mediaRoot;
builder.Environment.WebRootFileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(mediaRoot);

var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
jwtSettings.Validate();
builder.Services.AddSingleton(jwtSettings);
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddDataProtection();
builder.Services.Configure<PasswordRecoverySettings>(builder.Configuration.GetSection("PasswordRecovery"));
if (builder.Environment.IsDevelopment())
    builder.Services.PostConfigure<PasswordRecoverySettings>(settings =>
    {
        if (string.IsNullOrWhiteSpace(settings.CustomerAppUrl)) settings.CustomerAppUrl = "http://localhost:1423";
    });
builder.Services.AddScoped<IPasswordResetEmailSender, PasswordResetEmailSender>();
builder.Services.AddScoped<PasswordRecoveryService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("ai-chat", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("password-recovery", context => RateLimitPartition.GetFixedWindowLimiter(
        $"{context.Connection.RemoteIpAddress}:{context.Request.Path}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0
        }));
});

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
var databaseConnection = GetDatabaseConnection(builder.Configuration);
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(databaseConnection,
        sql => sql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name)));
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IBranchService, BranchService>();
builder.Services.AddScoped<IProductImageService, ProductImageService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<ICardPaymentProvider, PayHerePaymentProvider>();
builder.Services.Configure<PayHereSettings>(builder.Configuration.GetSection("PayHere"));
builder.Services.AddScoped<IDeliveryService, DeliveryService>();
builder.Services.AddScoped<IDeliveryStaffService, DeliveryStaffService>();
builder.Services.AddSingleton<TheSecret.API.Storage.DeliveryStaffPhotoStorage>();
builder.Services.Configure<AiSettings>(builder.Configuration.GetSection("Ai"));
builder.Services.AddHttpClient<IAiChatService, GeminiChatService>();
builder.Services.AddScoped<IDeliveryOptionsService, DeliveryOptionsService>();
builder.Services.Configure<DeliverySchedulingSettings>(builder.Configuration.GetSection("DeliveryScheduling"));
builder.Services.Configure<DeliveryRoutingSettings>(builder.Configuration.GetSection("DeliveryRouting"));
builder.Services.AddScoped<IDeliveryRoutingService, DeliveryRoutingService>();
builder.Services.AddScoped<IBranchDeliveryPricingService, BranchDeliveryPricingService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ClassificationService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<ICouponService, CouponService>();
builder.Services.AddScoped<IMarketingService, MarketingService>();
builder.Services.AddScoped<IStoreSettingsService, StoreSettingsService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<AuthSession>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<CustomerAccountService>();
builder.Services.AddScoped<CustomOrderCheckoutService>();
builder.Services.AddScoped<IAdminDirectoryService, AdminDirectoryService>();
builder.Services.AddHostedService<AdminUserInitializer>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = "CookieOrBearer";
        options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddPolicyScheme("CookieOrBearer", "Cookie or JWT Bearer", options =>
    {
        options.ForwardDefaultSelector = context =>
            (context.Request.Headers.Authorization.ToString().StartsWith("Bearer", StringComparison.OrdinalIgnoreCase) || (context.Request.Path.StartsWithSegments("/hubs/chat") && context.Request.Query.ContainsKey("access_token")))
                ? JwtBearerDefaults.AuthenticationScheme
                : CustomerSessionCookies.Scheme(context.Request);
    })
    .AddCookie(options => ConfigureSessionCookie(options, "TheSecret.Auth"))
    .AddCookie(CustomerSessionCookies.CustomerScheme, options => ConfigureSessionCookie(options, "TheSecret.Customer.Auth"))
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30)
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.Request.Path.StartsWithSegments("/hubs/chat") && !context.Request.Headers.ContainsKey("Authorization")) context.Token = context.Request.Query["access_token"];
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                var user = int.TryParse(id, out var userId) ? authService.GetById(userId) : null;
                if (user is null
                    || user.Role != context.Principal?.FindFirstValue("role")
                    || authService.SessionVersion != context.Principal?.FindFirstValue("session_version")
                    || !await context.HttpContext.RequestServices.GetRequiredService<PasswordRecoveryService>()
                        .HasCurrentStampAsync(userId, context.Principal?.FindFirstValue("password_stamp")))
                {
                    context.Fail("The user session is no longer valid.");
                }

            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in PermissionCatalog.All)
        options.AddPolicy(permission, policy => policy.RequireAuthenticatedUser().AddRequirements(new TheSecret.API.Authorization.PermissionRequirement(permission)));
});
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, TheSecret.API.Authorization.PermissionAuthorizationHandler>();
builder.Services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, TheSecret.API.Authorization.TeamPermissionHandler>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<IChatService, ChatService>();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();



builder.Services.Configure<EmailSettings>(
builder.Configuration.GetSection("EmailSettings"));

builder.Services.AddScoped<IEmailService, EmailService>();

// Vendor Management
builder.Services.AddScoped<IVendorService, VendorService>();

// Order Q&A Management
builder.Services.AddScoped<
    IOrderQuestionService,
    OrderQuestionService>();

// Calendar Management
builder.Services.AddScoped<ICalendarService, CalendarService>();    

// Todo Task Management
builder.Services.AddScoped<
    ITodoTaskService,
    TodoTaskService>();
    

builder.Services.Configure<BankTransferSettings>(builder.Configuration.GetSection("BankTransfer"));
builder.Services.Configure<CodSettings>(builder.Configuration.GetSection("CashOnDelivery"));

builder.Services.AddScoped<IProductEnhancedService, ProductEnhancedService>();
builder.Services.AddScoped<IBrandStoryService, BrandStoryService>();
builder.Services.AddScoped<IProductVariantService, ProductVariantService>();
builder.Services.AddScoped<TheSecret.API.Services.Returns.IReturnOrderGateway, TheSecret.API.Services.Returns.ReturnOrderGateway>();
builder.Services.AddScoped<TheSecret.API.Services.Returns.ReturnPolicyService>();
builder.Services.AddScoped<TheSecret.API.Services.Returns.ReturnManagementService>();
builder.Services.AddScoped<GiftBoxService>();
builder.Services.AddScoped<CatalogAttributeService>();
builder.Services.AddScoped<CakeRequestService>();
builder.AddProductionHosting();
var app = builder.Build();
app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger(options => options.RouteTemplate = "openapi/{documentName}.json");
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "TheSecret.API v1"));
}

// The local Angular proxy uses the HTTP development endpoint.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseProductionHosting();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHub<TheSecret.API.Hubs.ChatHub>("/hubs/chat", options => options.CloseOnAuthenticationExpiration = true);

app.UseStaticFiles();

app.MapGet("/api/health", () =>
    Results.Ok(new
    {
        status = "Healthy",
        application = "TheSecret.API",
        timestamp = DateTime.UtcNow
    }))
    .AllowAnonymous();


app.Run();

static string GetDatabaseConnection(IConfiguration configuration)
{
    var connection = configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connection))
        throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection using User Secrets or ConnectionStrings__DefaultConnection.");
    return connection;
}

void ConfigureSessionCookie(CookieAuthenticationOptions options, string cookieName)
{
    options.Cookie.Name = cookieName;
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
    options.SlidingExpiration = false;
    options.Events.OnValidatePrincipal = async context =>
    {
        var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var user = int.TryParse(id, out var userId) ? authService.GetById(userId) : null;
        if (user is null
            || user.Role != context.Principal?.FindFirstValue(ClaimTypes.Role)
            || authService.SessionVersion != context.Principal?.FindFirstValue("session_version")
            || !await context.HttpContext.RequestServices.GetRequiredService<PasswordRecoveryService>()
                .HasCurrentStampAsync(userId, context.Principal?.FindFirstValue("password_stamp")))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(context.Scheme.Name);
        }
    };
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
}


