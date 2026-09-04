using System.Net;
using System.Net.Http.Json;
using CryptoTracker.API.Data;
using CryptoTracker.API.DTOs;
using CryptoTracker.API.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CryptoTracker.API.Tests;

/// <summary>
/// Regression coverage: /api/Auth/login (and register/forgot-password/reset-password) is
/// rate-limited (policy "auth", 10 requests/minute/IP, see Program.cs) so scripted
/// credential-stuffing against these public, unauthenticated endpoints is throttled.
/// Ordinary authenticated application traffic on other controllers is untouched by this
/// policy — not re-asserted here since no other test in the suite has ever failed with 429.
/// </summary>
public class RateLimitingTests : IClassFixture<RateLimitApiFactory>
{
    private readonly RateLimitApiFactory _factory;

    public RateLimitingTests(RateLimitApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Login_ExceedingPermitLimit_Returns429()
    {
        var client = _factory.CreateClient();
        var body = new LoginRequest("nobody", "wrong-password-123");

        HttpResponseMessage? last = null;
        for (var i = 0; i < 11; i++)
        {
            last = await client.PostAsJsonAsync("/api/Auth/login", body);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
    }
}

public class RateLimitApiFactory : WebApplicationFactory<Program>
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
