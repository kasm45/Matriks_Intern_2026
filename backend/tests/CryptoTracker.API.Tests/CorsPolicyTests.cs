using CryptoTracker.API.Data;
using CryptoTracker.API.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CryptoTracker.API.Tests;

/// <summary>
/// Unit coverage for CorsOriginResolver — the CORS origin-selection rules extracted from
/// Program.cs (Development always allows the CRA dev server; outside Development, only
/// explicitly configured origins are ever allowed, and unconfigured means "empty", i.e.
/// deny by default, never AllowAnyOrigin).
/// </summary>
public class CorsOriginResolverTests
{
    [Fact]
    public void Development_AlwaysIncludesLocalDevOrigin()
    {
        var result = CorsOriginResolver.Resolve(configuredOrigins: null, isDevelopment: true);

        Assert.Contains(CorsOriginResolver.LocalDevOrigin, result);
    }

    [Fact]
    public void Development_IncludesLocalDevOrigin_AlongsideConfiguredOnes()
    {
        var result = CorsOriginResolver.Resolve(
            configuredOrigins: ["https://staging.example.com"], isDevelopment: true);

        Assert.Contains(CorsOriginResolver.LocalDevOrigin, result);
        Assert.Contains("https://staging.example.com", result);
        Assert.Equal(2, result.Length);
    }

    [Fact]
    public void Development_DoesNotDuplicateLocalDevOrigin_IfAlreadyConfigured()
    {
        var result = CorsOriginResolver.Resolve(
            configuredOrigins: [CorsOriginResolver.LocalDevOrigin], isDevelopment: true);

        Assert.Single(result);
    }

    [Fact]
    public void NonDevelopment_WithNoConfiguredOrigins_ReturnsEmpty()
    {
        var result = CorsOriginResolver.Resolve(configuredOrigins: null, isDevelopment: false);

        Assert.Empty(result);
        Assert.DoesNotContain(CorsOriginResolver.LocalDevOrigin, result);
    }

    [Fact]
    public void NonDevelopment_ReturnsOnlyConfiguredOrigins_NeverLocalDevOrigin()
    {
        var result = CorsOriginResolver.Resolve(
            configuredOrigins: ["https://app.example.com"], isDevelopment: false);

        Assert.Equal(["https://app.example.com"], result);
    }
}

/// <summary>
/// End-to-end confirmation that the fail-safe behavior is actually wired into the real
/// CORS middleware: outside Development with nothing configured (the WebApplicationFactory
/// "Testing" environment satisfies "not Development"), a cross-origin preflight is denied
/// rather than allowed. The Development-allows-localhost:3000 and configured-origin-allowed
/// branches are covered above at the unit level (see CorsOriginResolverTests) — exercising
/// them end-to-end would require starting the app in "Development", which triggers a real
/// SQL Server connection/migration at startup (see Program.cs) and cannot be safely
/// simulated against an in-memory provider in this test host.
/// </summary>
public class CorsPolicyIntegrationTests
{
    [Fact]
    public async Task NoAllowedOriginsConfigured_DeniesCrossOriginPreflight()
    {
        await using var factory = new NoCorsConfigFactory();
        var client = factory.CreateClient();

        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/Auth/login");
        request.Headers.Add("Origin", "https://evil-or-unconfigured.example.com");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private sealed class NoCorsConfigFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.AddDbContext<AppDbContext>(options =>
                    options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
            });
            builder.ConfigureTestServices(services =>
            {
                foreach (var descriptor in services
                             .Where(d => d.ImplementationType == typeof(BotMonitorService) ||
                                         d.ImplementationType == typeof(AlertMonitorService))
                             .ToList())
                {
                    services.Remove(descriptor);
                }
            });
        }
    }
}
