using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Xunit;

namespace TheSecret.Tests;

public sealed class ProductionDeploymentTests
{
    private static ProcessStartInfo Start(int port)
    {
        var start = TestPaths.StartDotnet(TestPaths.ApiAssembly);
        start.WorkingDirectory = TestPaths.ApiRoot;
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add($"http://127.0.0.1:{port}");
        // Every connection is deliberately unusable: startup/health must never migrate or query SQL.
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
        start.Environment["DOTNET_ENVIRONMENT"] = "Production";
        // Simulate the trusted loopback IIS proxy's HTTPS forwarding for this local HTTP listener.
        start.Environment["ASPNETCORE_FORWARDEDHEADERS_ENABLED"] = "true";
        start.Environment["ConnectionStrings__DefaultConnection"] = "Server=unused.invalid;Database=DeploymentTest;User ID=test;Password=test;Encrypt=True;TrustServerCertificate=False;Connect Timeout=1";
        start.Environment["Jwt__SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        start.Environment["Hosting__AllowedOrigins__0"] = "https://frontend.example.test";
        return start;
    }

    [Fact]
    public async Task ProductionStartsFromEnvironmentWithoutDatabaseAccessAndRestrictsCors()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        using var process = Process.Start(Start(port))!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        try
        {
            using var client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
                { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
            // CORS preflight runs before endpoint authorization; no SQL is involved.
            for (var attempt = 0; ; attempt++)
            {
                Assert.False(process.HasExited, "Production startup failed (output intentionally withheld).");
                try
                {
                    using var request = Preflight("https://frontend.example.test");
                    using var response = await client.SendAsync(request);
                    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
                    Assert.Equal("https://frontend.example.test", response.Headers.GetValues("Access-Control-Allow-Origin").Single());
                    break;
                }
                catch (HttpRequestException) when (attempt < 100) { await Task.Delay(100); }
            }
            using var denied = Preflight("https://untrusted.example.test");
            using var deniedResponse = await client.SendAsync(denied);
            Assert.False(deniedResponse.Headers.Contains("Access-Control-Allow-Origin"));
            using var health = new HttpRequestMessage(HttpMethod.Get, "/api/health");
            health.Headers.Add("X-Forwarded-Proto", "https");
            using var healthResponse = await client.SendAsync(health);
            Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            await Task.WhenAll(stdout, stderr);
        }
    }

    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/health");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("X-Forwarded-Proto", "https");
        return request;
    }

    [Theory]
    [InlineData("Hosting__AllowedOrigins__0", "http://localhost:4200", "Set Hosting:AllowedOrigins")]
    [InlineData("Hosting__AllowedOrigins__0", "https://*.example.test", "Set Hosting:AllowedOrigins")]
    [InlineData("Jwt__SigningKey", "", "Configure Jwt:SigningKey")]
    [InlineData("ConnectionStrings__DefaultConnection", "", "Configure ConnectionStrings:DefaultConnection")]
    public async Task ProductionRejectsUnsafeOrMissingConfiguration(string key, string value, string expected)
    {
        var start = Start(0);
        start.Environment[key] = value;
        using var process = new Process { StartInfo = start };
        var fatal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stdoutClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hostStarted = 0;
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) stdoutClosed.TrySetResult();
            else if (e.Data.Contains("Now listening on:", StringComparison.Ordinal)) Interlocked.Exchange(ref hostStarted, 1);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) stderrClosed.TrySetResult();
            else if (e.Data.StartsWith("Unhandled exception. System.InvalidOperationException:", StringComparison.Ordinal)
                && e.Data.Contains(expected, StringComparison.Ordinal)) fatal.TrySetResult();
        };
        Assert.True(process.Start());
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try
        {
            var exited = process.WaitForExitAsync();
            var observed = await Task.WhenAny(fatal.Task, exited, Task.Delay(TimeSpan.FromSeconds(45)));
            if (observed == exited)
                await Task.WhenAll(stdoutClosed.Task, stderrClosed.Task).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(fatal.Task.IsCompletedSuccessfully, "Expected fatal startup validation was not observed (output withheld).");
            Assert.Equal(0, Volatile.Read(ref hostStarted));
            // Windows crash reporting can delay OS process termination after the CLR has
            // already reported an unhandled startup exception. Do not wait 30s for WER.
            if (await Task.WhenAny(exited, Task.Delay(TimeSpan.FromSeconds(2))) != exited && !process.HasExited)
                process.Kill(entireProcessTree: true);
            await exited.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.NotEqual(0, process.ExitCode);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            await Task.WhenAll(stdoutClosed.Task, stderrClosed.Task).WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
