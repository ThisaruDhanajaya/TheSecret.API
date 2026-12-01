using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using TheSecret.API.Authorization;
using TheSecret.API.Controllers.Admin;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Permissions;
using TheSecret.Models.Entities;
using TheSecret.Services.Interfaces;
using Xunit;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authentication;
using TheSecret.Services.Implementations;

namespace TheSecret.Tests.Unit;

public sealed class TeamWorkflowTests
{
    [Fact]
    public async Task StoredGrantsControlRealTaskHttpRequestsAndRevocationTakesEffectImmediately()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using (var seed = new ApplicationDbContext(options))
        {
            seed.Users.Add(new User {Id = 1, FullName = "Staff", Email = "staff@example.test", Role = "Staff", PasswordHash = "seed"});
            seed.RolePermissions.Add(new RolePermission {RoleName = "Staff", PermissionKey = "tasks.view"});
            await seed.SaveChangesAsync();
        }
        var builder = WebApplication.CreateBuilder(); builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddScoped(_ => new ApplicationDbContext(options));
        builder.Services.AddScoped<IPermissionService, PermissionService>();
        builder.Services.AddScoped<ITodoTaskService, TodoTaskService>();
        builder.Services.AddScoped<IAuthorizationHandler, TeamPermissionHandler>();
        builder.Services.AddAuthentication("TeamTest").AddScheme<AuthenticationSchemeOptions, TheSecret.Tests.StaffTestAuth>("TeamTest", _ => {});
        builder.Services.AddAuthorization(); builder.Services.AddControllers().AddApplicationPart(typeof(StaffController).Assembly);
        await using var app = builder.Build();
        app.UseAuthentication(); app.UseAuthorization(); app.MapControllers(); await app.StartAsync();
        try
        {
            using var http = new HttpClient {BaseAddress = new Uri(app.Urls.Single())};
            http.DefaultRequestHeaders.Add("Test-Role", "Staff");
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/admin/tasks")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/admin/tasks/assignees")).StatusCode);
            var payload = new {title = "Prepare orders", priority = "Medium", status = "Pending", assignedToUserId = 1};
            Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync("/api/admin/tasks", payload)).StatusCode);
            await using (var grant = new ApplicationDbContext(options))
            { grant.RolePermissions.Add(new RolePermission {RoleName = "Staff", PermissionKey = "tasks.create"}); await grant.SaveChangesAsync(); }
            Assert.Equal(HttpStatusCode.Created, (await http.PostAsJsonAsync("/api/admin/tasks", payload)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsJsonAsync("/api/admin/staff", new {fullName = "Escalation", email = "x@example.test", password = "long-test-password", role = "Admin"})).StatusCode);
            await using (var revoke = new ApplicationDbContext(options))
            { revoke.RolePermissions.RemoveRange(await revoke.RolePermissions.Where(p => p.PermissionKey == "tasks.view").ToListAsync()); await revoke.SaveChangesAsync(); }
            Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/admin/tasks")).StatusCode);
        }
        finally { await app.StopAsync(); }
    }
    [Theory]
    [InlineData("Staff", "TodoTasks", "GET", "tasks.view", true)]
    [InlineData("BranchManager", "TodoTasks", "POST", "tasks.create", true)]
    [InlineData("Staff", "TodoTasks", "POST", "tasks.view", false)]
    [InlineData("Staff", "TodoTasks", "DELETE", "tasks.edit", false)]
    [InlineData("Staff", "Staff", "POST", "roles.create", false)]
    [InlineData("Staff", "Permissions", "PUT", "permissions.edit", false)]
    [InlineData("Customer", "TodoTasks", "GET", "tasks.view", false)]
    [InlineData("Staff", "Unknown", "GET", "tasks.view", false)]
    public async Task TeamAccessRequiresTheOperationGrant(string role, string controller, string method, string grant, bool allowed)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;
        http.SetEndpoint(new Endpoint(_ => Task.CompletedTask,
            new EndpointMetadataCollection(new ControllerActionDescriptor { ControllerName = controller, ActionName = "Create" }), "test"));
        var requirement = new RolesAuthorizationRequirement(new[] { "Admin" });
        var principal = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, role) }, "test"));
        var context = new AuthorizationHandlerContext(new[] { requirement }, principal, http);
        await new TeamPermissionHandler(new Grants(grant)).HandleAsync(context);
        Assert.Equal(allowed, context.HasSucceeded);
    }

    [Fact]
    public async Task ExplicitPoliciesDoNotRequireAnUnrelatedInferredGrant()
    {
        var http = new DefaultHttpContext(); http.Request.Method = "POST";
        http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(
            new ControllerActionDescriptor { ControllerName = "DeliveryStaff", ActionName = "Photo" },
            new AuthorizeAttribute { Policy = "deliveries.edit" }), "test"));
        var requirement = new RolesAuthorizationRequirement(new[] { "Admin" });
        var context = new AuthorizationHandlerContext(new[] {requirement},
            new ClaimsPrincipal(new ClaimsIdentity(new[] {new Claim(ClaimTypes.Role, "Staff")}, "test")), http);
        await new TeamPermissionHandler(new Grants("deliveries.edit")).HandleAsync(context);
        Assert.True(context.HasSucceeded);
    }

    [Fact]
    public async Task AccountCreationHashesPasswordsAndRespectsTheSelectedRole()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var hasher = new PasswordHasher<User>();
        var controller = new StaffController(db, hasher) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        var result = await controller.Create(new CreateStaffRequest {FullName = " Team Admin ", Email = "admin@example.test", Password = "long-test-password", Role = "Admin"}, default);
        Assert.Equal(201, Assert.IsType<ObjectResult>(result).StatusCode);
        var user = await db.Users.SingleAsync();
        Assert.Equal("Admin", user.Role); Assert.Equal("Team Admin", user.FullName);
        Assert.NotEqual("long-test-password", user.PasswordHash);
        Assert.NotEqual(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, user.PasswordHash, "long-test-password"));
    }

    [Fact]
    public async Task AnAdministratorCannotDisableOrDemoteTheirOwnAccount()
    {
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] {new Claim(ClaimTypes.NameIdentifier, "1")}, "test")) };
        var controller = new StaffController(db, new PasswordHasher<User>()) {ControllerContext = new ControllerContext {HttpContext = http}};
        Assert.IsType<BadRequestObjectResult>(await controller.Status(1, new StaffStatusRequest {IsActive = false}, default));
        Assert.IsType<BadRequestObjectResult>(await controller.Role(1, new TeamRoleRequest {Role = "Staff"}, default));
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Vendor")]
    [InlineData("SuperAdmin")]
    public void AccountRoleChangesRejectUnsupportedRoles(string role)
    {
        var request = new TeamRoleRequest { Role = role };
        Assert.False(Validator.TryValidateObject(request, new ValidationContext(request), new List<ValidationResult>(), true));
    }

    private sealed class Grants(string key) : IPermissionService
    {
        public Task<bool> HasPermissionAsync(string role, string permission, CancellationToken ct = default) => Task.FromResult(permission == key);
        public Task<List<RolePermissionsResponse>> GetAllRolesAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RolePermissionsResponse> GetRoleAsync(string role, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<RolePermissionsResponse> ReplaceAsync(string role, IEnumerable<string> permissions, int changedBy, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<List<PermissionAuditResponse>> GetAuditAsync(CancellationToken ct = default) => throw new NotSupportedException();
    }
}
