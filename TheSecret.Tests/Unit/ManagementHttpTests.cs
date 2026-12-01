using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheSecret.Data.Context;
using TheSecret.Models.DTOs.Auth;
using TheSecret.Models.Entities;
using Xunit;
namespace TheSecret.Tests;
public sealed class ManagementHttpTests
{
    [Fact]
    public async Task ModulesWorkThroughHttpAndSignalRAgainstIsolatedSqlDatabase()
    {
        var connection = $@"Server=(localdb)\MSSQLLocalDB;Database=TheSecret_Management_{Guid.NewGuid():N};Trusted_Connection=True;TrustServerCertificate=True";
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options);
        Process? api = null;
        try
        {
            await db.Database.MigrateAsync();
            const string password = "Test-password-123!";
            var hasher = new PasswordHasher<User>();
            var adminUser = new User { Email = "admin@example.test", FullName = "Admin", Role = "Admin" };
            var customerUser = new User { Email = "customer@example.test", FullName = "Customer", Role = "Customer" };
            var otherUser = new User { Email = "other@example.test", FullName = "Other", Role = "Customer" };
            foreach (var user in new[] { adminUser, customerUser, otherUser }) { user.PasswordHash = hasher.HashPassword(user, password); db.Users.Add(user); }
            await db.SaveChangesAsync();
            var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
            var start = TestPaths.StartDotnet(TestPaths.ApiAssembly); start.WorkingDirectory = TestPaths.ApiRoot;
            start.ArgumentList.Add("--urls"); start.ArgumentList.Add($"http://127.0.0.1:{port}");
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
            start.Environment["ConnectionStrings__DefaultConnection"] = connection;
            start.Environment["BankTransfer__BankName"] = "Test bank";
            start.Environment["BankTransfer__AccountName"] = "Test store";
            start.Environment["BankTransfer__AccountNumber"] = "123456";
            start.Environment["Auth__Admin__Email"] = ""; start.Environment["Auth__Admin__Password"] = "";
            api = Process.Start(start)!;
            var stdout = api.StandardOutput.ReadToEndAsync(); var stderr = api.StandardError.ReadToEndAsync();
            using var anonymous = Client(); using var admin = Client(); using var customer = Client(); using var other = Client();
            for (var attempt = 0; ; attempt++)
            {
                Assert.False(api.HasExited, "Isolated API exited unexpectedly.");
                try { using var ready = await anonymous.GetAsync("openapi/v1.json"); ready.EnsureSuccessStatusCode(); break; }
                catch (HttpRequestException) when (attempt < 50) { await Task.Delay(100); }
            }
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/admin/tasks")).StatusCode);
            var adminToken = await Login(admin, adminUser.Email);
            await Login(customer, customerUser.Email); await Login(other, otherUser.Email);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("api/admin/tasks")).StatusCode);
            using var taskResponse = await admin.PostAsJsonAsync("api/admin/tasks", new { title = "Call vendor", priority = "High", assignedToUserId = adminUser.Id, dueAt = DateTime.UtcNow.AddDays(1) });
            Assert.Equal(HttpStatusCode.Created, taskResponse.StatusCode);
            using var badTask = await admin.PostAsJsonAsync("api/admin/tasks", new { title = " ", priority = "Invalid" }); Assert.Equal(HttpStatusCode.BadRequest, badTask.StatusCode);
            using var meeting = await admin.PostAsJsonAsync("api/admin/calendar", new { title = "Vendor meeting", category = "Vendor", startAt = DateTime.UtcNow, endAt = DateTime.UtcNow.AddHours(1) }); Assert.Equal(HttpStatusCode.Created, meeting.StatusCode);
            using var vendor = await admin.PostAsJsonAsync("api/admin/vendors", new { businessName = "Supplier", email = "supplier@example.test", phone = "0771234567" }); Assert.Equal(HttpStatusCode.Created, vendor.StatusCode);
            using var faq = await admin.PostAsJsonAsync("api/support/faqs", new { category = "Shipping", question = "When?", answer = "Tomorrow", isPublished = true }); Assert.Equal(HttpStatusCode.Created, faq.StatusCode);
            Assert.Single((await anonymous.GetFromJsonAsync<JsonElement>("api/support/faqs?category=Shipping")).EnumerateArray());
            var faqId = (await faq.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
            (await admin.DeleteAsync($"api/support/faqs/{faqId}")).EnsureSuccessStatusCode();
            Assert.Empty((await anonymous.GetFromJsonAsync<JsonElement>("api/support/faqs")).EnumerateArray());
            // A browser-style access_token query authenticates the real SignalR WebSocket endpoint.
            using var socket = new ClientWebSocket();
            using var socketTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}/hubs/chat?access_token={Uri.EscapeDataString(adminToken)}"), socketTimeout.Token);
            await SendFrame(socket, "{\"protocol\":\"json\",\"version\":1}", socketTimeout.Token);
            Assert.Contains("{}", await ReceiveFrame(socket, socketTimeout.Token));
            await SendFrame(socket, JsonSerializer.Serialize(new { type = 1, invocationId = "join", target = "JoinConversation", arguments = new[] { customerUser.Id } }), socketTimeout.Token);
            Assert.DoesNotContain("error", await ReceiveFrame(socket, socketTimeout.Token));
            using var sent = await customer.PostAsJsonAsync($"api/chat/conversations/{customerUser.Id}/messages", new { message = "Hello support" }); sent.EnsureSuccessStatusCode();
            Assert.Contains("MessageReceived", await ReceiveFrame(socket, socketTimeout.Token));
            Assert.Single((await admin.GetFromJsonAsync<JsonElement>("api/chat/conversations")).EnumerateArray());
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"api/chat/conversations/{customerUser.Id}/messages")).StatusCode);
            (await admin.PutAsJsonAsync("api/admin/permissions/roles/Staff", new { permissions = new[] { "chat.view" } })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("api/chat/conversations")).StatusCode);
            Assert.Single((await admin.GetFromJsonAsync<JsonElement>("api/admin/permissions/audit")).EnumerateArray());
            // Payment APIs enforce customer ownership and Admin-only reconciliation.
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/payments/bank-transfer/instructions")).StatusCode);
            var instructions = await customer.GetFromJsonAsync<JsonElement>("api/payments/bank-transfer/instructions"); Assert.Equal("123456", instructions.GetProperty("accountNumber").GetString());
            var paymentAddress = new Address { UserId = customerUser.Id, RecipientName = "Buyer", PhoneNumber = "0771234567", AddressLine1 = "Test street", City = "Colombo" };
            db.Addresses.Add(paymentAddress); await db.SaveChangesAsync();
            var bankOrder = new Order { UserId = customerUser.Id, AddressId = paymentAddress.Id, TotalAmount = 100, Subtotal = 100 };
            var codOrder = new Order { UserId = customerUser.Id, AddressId = paymentAddress.Id, TotalAmount = 100, Subtotal = 100, Status = "Delivered" };
            db.Orders.AddRange(bankOrder, codOrder); await db.SaveChangesAsync();
            using var card = await customer.PostAsJsonAsync("api/payments/initiate", new { orderId = bankOrder.Id, paymentMethod = "Card" }); Assert.Equal(HttpStatusCode.BadRequest, card.StatusCode);
            var cardSession = new { orderId = bankOrder.Id, expectedAmount = 100, billingName = "Customer", billingEmail = "customer@example.test" };
            Assert.Equal(HttpStatusCode.Conflict, (await customer.PostAsJsonAsync("api/payments/card/session", cardSession)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync("api/payments/card/session", cardSession)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await customer.PostAsJsonAsync("api/payments/card/session", new { orderId = bankOrder.Id, expectedAmount = 100, billingName = "Customer", billingEmail = "invalid" })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await customer.PostAsJsonAsync("api/payments/card/session", new { orderId = bankOrder.Id, expectedAmount = 100, billingName = "Customer", billingEmail = "customer@example.test", cardNumber = "unexpected-field" })).StatusCode);
            using var bankStart = await customer.PostAsJsonAsync("api/payments/initiate", new { orderId = bankOrder.Id, paymentMethod = "BankTransfer" }); bankStart.EnsureSuccessStatusCode();
            var bankId = (await bankStart.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("paymentId").GetInt32();
            Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync($"api/payments/orders/{bankOrder.Id}/bank-reference", new { reference = "foreign" })).StatusCode);
            (await customer.PostAsJsonAsync($"api/payments/orders/{bankOrder.Id}/bank-reference", new { reference = "customer-reference" })).EnsureSuccessStatusCode();
            var verifyBody = new { bankTransactionId = "HTTP-BANK-1", confirmedAmount = 100 };
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.PostAsJsonAsync($"api/admin/payments/{bankId}/verify-bank", verifyBody)).StatusCode);
            var pendingPayments = await admin.GetFromJsonAsync<JsonElement>("api/admin/payments/pending?page=1&pageSize=10");
            Assert.Equal("Submitted", pendingPayments.GetProperty("items")[0].GetProperty("bankClaimStatus").GetString());
            (await admin.PostAsJsonAsync($"api/admin/payments/{bankId}/reject-bank", new { reason = "Check reference" })).EnsureSuccessStatusCode();
            using var proofForm = new MultipartFormDataContent();
            proofForm.Add(new StringContent("Sender"), "senderName");
            proofForm.Add(new StringContent(DateTime.UtcNow.ToString("yyyy-MM-dd")), "transferDate");
            var proofContent = new ByteArrayContent("%PDF-1.4\nTest receipt"u8.ToArray());
            proofContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            proofForm.Add(proofContent, "file", "receipt.pdf");
            (await customer.PostAsync($"api/payments/orders/{bankOrder.Id}/proof", proofForm)).EnsureSuccessStatusCode();
            var waitingOrder = await customer.GetFromJsonAsync<JsonElement>($"api/orders/{bankOrder.Id}");
            Assert.Equal("Submitted", waitingOrder.GetProperty("paymentSummary").GetProperty("bankClaimStatus").GetString());
            Assert.Equal("BankTransfer", waitingOrder.GetProperty("paymentSummary").GetProperty("method").GetString());
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync($"api/admin/payments/{bankId}/details")).StatusCode);
            var reviewDetails = await admin.GetFromJsonAsync<JsonElement>($"api/admin/payments/{bankId}/details");
            Assert.Equal("Sender", reviewDetails.GetProperty("senderName").GetString());
            Assert.Equal("receipt.pdf", reviewDetails.GetProperty("proofFileName").GetString());
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"api/payments/{bankId}/proof")).StatusCode);
            using var downloaded = await admin.GetAsync($"api/admin/payments/{bankId}/proof"); downloaded.EnsureSuccessStatusCode();
            Assert.Equal("attachment", downloaded.Content.Headers.ContentDisposition!.DispositionType);
            Assert.Equal("nosniff", downloaded.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("%PDF-1.4\nTest receipt", await downloaded.Content.ReadAsStringAsync());
            (await admin.PostAsJsonAsync($"api/admin/payments/{bankId}/verify-bank", verifyBody)).EnsureSuccessStatusCode();
            (await admin.PostAsJsonAsync($"api/admin/payments/{bankId}/verify-bank", verifyBody)).EnsureSuccessStatusCode();
            var confirmedBank = await customer.GetFromJsonAsync<JsonElement>($"api/orders/{bankOrder.Id}");
            Assert.Equal("Confirmed", confirmedBank.GetProperty("status").GetString());
            Assert.Equal("Paid", confirmedBank.GetProperty("paymentSummary").GetProperty("status").GetString());
            var cashActiveOrder = new Order { UserId = customerUser.Id, AddressId = paymentAddress.Id, TotalAmount = 100, Subtotal = 100, Fulfillment = "Pickup" };
            db.Orders.Add(cashActiveOrder); await db.SaveChangesAsync();
            (await customer.PostAsJsonAsync("api/payments/initiate", new { orderId = cashActiveOrder.Id, paymentMethod = "COD", expectedAmount = 100 })).EnsureSuccessStatusCode();
            var confirmedCash = await customer.GetFromJsonAsync<JsonElement>($"api/orders/{cashActiveOrder.Id}");
            Assert.Equal("Confirmed", confirmedCash.GetProperty("status").GetString());
            Assert.Equal("Pending", confirmedCash.GetProperty("paymentStatus").GetString());
            Assert.Equal("COD", confirmedCash.GetProperty("paymentSummary").GetProperty("method").GetString());
            var codPayment = new Payment { OrderId = codOrder.Id, Method = "COD", Amount = 100 };
            db.Payments.Add(codPayment); await db.SaveChangesAsync();
            (await admin.PostAsJsonAsync($"api/admin/payments/{codPayment.Id}/confirm-cod", new { collectedAmount = 100, note = "Cash reconciled" })).EnsureSuccessStatusCode();
            Assert.Equal(1, await db.CodCollections.CountAsync(c => c.PaymentId == codPayment.Id));
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("api/admin/payments/settings")).StatusCode);
            var paymentSettings = await admin.GetFromJsonAsync<TheSecret.Models.DTOs.Payments.PaymentConfiguration>("api/admin/payments/settings");
            paymentSettings!.CashOnDelivery.MinimumOrderAmount = 50;
            paymentSettings.CashOnDelivery.Surcharge = 25;
            (await admin.PutAsJsonAsync("api/admin/payments/settings", paymentSettings)).EnsureSuccessStatusCode();
            Assert.Equal(25, (await admin.GetFromJsonAsync<TheSecret.Models.DTOs.Payments.PaymentConfiguration>("api/admin/payments/settings"))!.CashOnDelivery.Surcharge);
            var checkoutPaymentSettings = await anonymous.GetFromJsonAsync<JsonElement>("api/checkout/options");
            Assert.Equal(25, checkoutPaymentSettings.GetProperty("codFee").GetDecimal());
            Assert.True(checkoutPaymentSettings.GetProperty("codEnabled").GetBoolean());
            Assert.NotNull((await db.StoreSettings.AsNoTracking().SingleAsync()).PaymentConfigurationJson);
            // Simulate Admin and storefront tabs sharing one browser cookie jar.
            var cookies = new CookieContainer();
            using var browserAdmin = new HttpClient(new HttpClientHandler { UseProxy = false, CookieContainer = cookies }) { BaseAddress = anonymous.BaseAddress };
            using var browserCustomer = new HttpClient(new HttpClientHandler { UseProxy = false, CookieContainer = cookies }) { BaseAddress = anonymous.BaseAddress };
            browserCustomer.DefaultRequestHeaders.Add("X-Session-Scope", "Customer");
            (await browserCustomer.PostAsJsonAsync("api/auth/login", new { email = customerUser.Email, password })).EnsureSuccessStatusCode();
            (await browserAdmin.PostAsJsonAsync("api/auth/login", new { email = adminUser.Email, password })).EnsureSuccessStatusCode();
            Assert.Equal(customerUser.Id, (await browserCustomer.GetFromJsonAsync<UserResponse>("api/auth/me"))!.Id);
            Assert.Equal(adminUser.Id, (await browserAdmin.GetFromJsonAsync<UserResponse>("api/auth/me"))!.Id);
            Assert.Equal(HttpStatusCode.Unauthorized, (await browserCustomer.PostAsJsonAsync("api/auth/login", new { email = adminUser.Email, password })).StatusCode);
            Assert.Equal(customerUser.Id, (await browserCustomer.GetFromJsonAsync<UserResponse>("api/auth/me"))!.Id);
            Assert.Equal("123456", (await browserCustomer.GetFromJsonAsync<JsonElement>("api/payments/bank-transfer/instructions")).GetProperty("accountNumber").GetString());
            Assert.Equal(HttpStatusCode.Forbidden, (await browserCustomer.GetAsync("api/admin/payments/settings")).StatusCode);
            (await browserAdmin.PostAsJsonAsync("api/auth/logout", new { })).EnsureSuccessStatusCode();
            (await browserCustomer.GetAsync("api/payments/bank-transfer/instructions")).EnsureSuccessStatusCode();
            (await browserCustomer.PostAsJsonAsync("api/auth/logout", new { })).EnsureSuccessStatusCode();
            Assert.Equal(HttpStatusCode.Unauthorized, (await browserCustomer.GetAsync("api/auth/me")).StatusCode);
            (await browserCustomer.PostAsJsonAsync("api/auth/login", new { email = customerUser.Email, password })).EnsureSuccessStatusCode();
            var resetHash = hasher.HashPassword(customerUser, "Replacement-password-123");
            await db.Users.Where(u => u.Id == customerUser.Id).ExecuteUpdateAsync(update => update.SetProperty(u => u.PasswordHash, resetHash));
            Assert.Equal(HttpStatusCode.Unauthorized, (await browserCustomer.GetAsync("api/auth/me")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await customer.GetAsync("api/payments/bank-transfer/instructions")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("api/auth/forgot-password", new { email = "invalid" })).StatusCode);
            for (var attempt = 0; attempt < 5; attempt++)
                Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("api/auth/reset-password", new { token = "invalid", password = "Reset-password-123456" })).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await anonymous.PostAsJsonAsync("api/auth/reset-password", new { token = "invalid", password = "Reset-password-123456" })).StatusCode);
            HttpClient Client() => new(new HttpClientHandler { UseProxy = false, UseCookies = false }) { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(15) };
            async Task<string> Login(HttpClient client, string email)
            {
                using var response = await client.PostAsJsonAsync("api/auth/token", new { email, password }); response.EnsureSuccessStatusCode();
                var token = (await response.Content.ReadFromJsonAsync<TokenResponse>())!.AccessToken;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token); return token;
            }
        }
        finally
        {
            if (api is { HasExited: false }) { api.Kill(entireProcessTree: true); await api.WaitForExitAsync(); }
            api?.Dispose(); await db.Database.EnsureDeletedAsync();
        }
    }
    private static Task SendFrame(ClientWebSocket socket, string json, CancellationToken ct) => socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json + (char)30)), WebSocketMessageType.Text, true, ct);
    private static async Task<string> ReceiveFrame(ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[16384]; var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct); return Encoding.UTF8.GetString(buffer, 0, result.Count);
    }
}
