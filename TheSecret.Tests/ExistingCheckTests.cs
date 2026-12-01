using System.Diagnostics;
using System.Text;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace TheSecret.Tests;

public sealed class ExistingCheckTests
{
    [Theory]
    [InlineData("AdminIntegration", "AdminIntegrationChecks")]
    [InlineData("Analytics", "AnalyticsChecks")]
    [InlineData("AuthPersistence", "AuthPersistenceChecks")]
    [InlineData("Branches", "BranchChecks")]
    [InlineData("Cart", "CartChecks")]
    [InlineData("Checkout", "CheckoutChecks")]
    [InlineData("OrderWorkflow", "OrderWorkflowChecks")]
    [InlineData("Classifications", "ClassificationChecks")]
    [InlineData("Coupons", "CouponChecks")]
    [InlineData("Deliveries", "DeliveryChecks")]
    [InlineData("DeliveryPricing", "DeliveryPricingChecks")]
    [InlineData("Marketing", "MarketingChecks")]
    [InlineData("Notifications", "NotificationChecks")]
    [InlineData("Postman", "PostmanChecks")]
    [InlineData("ProductExpiry", "ProductExpiryChecks")]
    [InlineData("Reports", "ReportChecks")]
    [InlineData("Reviews", "ReviewChecks")]
    [InlineData("Wishlist", "WishlistChecks")]
    [Trait("Category", "Integration")]
    public async Task ExistingSuitePasses(string folder, string assembly)
    {
        var legacyContracts = folder is "Analytics" or "Coupons" or "Notifications" or "Reviews";
        var path = Path.Combine(TestPaths.Root, "TheSecret.Tests", "Integration", folder);
        var start = TestPaths.StartDotnet(legacyContracts ? "run" :
            Path.Combine(path, "bin", TestPaths.Configuration, "net8.0", assembly + ".dll"));
        if (legacyContracts)
        {
            start.ArgumentList.Add("--project"); start.ArgumentList.Add(Path.Combine(path, assembly + ".csproj"));
            start.ArgumentList.Add("--configuration"); start.ArgumentList.Add(TestPaths.Configuration);
        }
        if (folder == "Postman") start.ArgumentList.Add("--run");
        using var process = Process.Start(start)!;
        var fatal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = CaptureErrorsAsync(process.StandardError, fatal);
        try
        {
            var exited = process.WaitForExitAsync();
            var completed = await Task.WhenAny(exited, fatal.Task, Task.Delay(TimeSpan.FromMinutes(5)));
            if (completed == fatal.Task && await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(2))) != exited && !process.HasExited)
                process.Kill(entireProcessTree: true);
            Assert.True(completed == exited || completed == fatal.Task, $"{assembly} exceeded its five-minute timeout.");
            await exited.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(process.ExitCode == 0, $"{assembly} exited {process.ExitCode}:\n{await stdout}\n{await stderr}");
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await Task.WhenAll(stdout, stderr).WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private static async Task<string> CaptureErrorsAsync(StreamReader reader, TaskCompletionSource fatal)
    {
        var output = new StringBuilder();
        while (await reader.ReadLineAsync() is { } line)
        {
            output.AppendLine(line);
            if (line.StartsWith("Unhandled exception.", StringComparison.Ordinal)) fatal.TrySetResult();
        }
        return output.ToString();
    }
}
