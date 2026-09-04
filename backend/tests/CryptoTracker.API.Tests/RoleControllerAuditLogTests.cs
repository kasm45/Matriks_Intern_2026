using System.Net;
using System.Net.Http.Headers;
using CryptoTracker.API.Data;
using CryptoTracker.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CryptoTracker.API.Tests;

/// <summary>
/// Verifies that role assignment/removal — a high-value privileged admin action — is
/// recorded in the same AuditLog table used for bot administration, without changing
/// the existing RoleController success/authorization behavior.
/// Reuses AdminApiFactory/AdminRoleAuthHandler defined in AdminAuditLogIntegrationTests.cs.
/// </summary>
public class RoleControllerAuditLogTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public RoleControllerAuditLogTests(AdminApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Assign_AsAdmin_CreatesRoleAssignedAudit()
    {
        var (roleId, targetUserId) = await SeedRoleAndUserAsync("Moderator-Assign");
        var client = CreateClient(userId: 10, role: "Admin", username: "admin");

        var response = await client.PostAsync($"/api/Role/{roleId}/assign/{targetUserId}", content: null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = await db.AuditLogs.SingleAsync(a =>
            a.Action == AuditLogActions.RoleAssigned && a.TargetId == targetUserId);

        Assert.Equal(10, log.ActorUserId);
        Assert.Contains($"RoleId={roleId}", log.Details);
        Assert.DoesNotContain("password", log.Details, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Remove_AsSuperAdmin_CreatesRoleRemovedAudit()
    {
        var (roleId, targetUserId) = await SeedRoleAndUserAsync("Moderator-Remove");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.UserRoles.Add(new UserRole { UserId = targetUserId, RoleId = roleId });
            await db.SaveChangesAsync();
        }

        var client = CreateClient(userId: 11, role: "SuperAdmin", username: "super");

        var response = await client.DeleteAsync($"/api/Role/{roleId}/remove/{targetUserId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        using var verifyScope = _factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = await verifyDb.AuditLogs.SingleAsync(a =>
            a.Action == AuditLogActions.RoleRemoved && a.TargetId == targetUserId);

        Assert.Equal(11, log.ActorUserId);
        Assert.Contains($"RoleId={roleId}", log.Details);
    }

    [Fact]
    public async Task Assign_NormalUser_Returns403_AndDoesNotAudit()
    {
        var (roleId, targetUserId) = await SeedRoleAndUserAsync("Moderator-Forbidden");
        var auditCountBefore = await CountAuditsAsync();
        var client = CreateClient(userId: 2, role: "User");

        var response = await client.PostAsync($"/api/Role/{roleId}/assign/{targetUserId}", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(auditCountBefore, await CountAuditsAsync());
    }

    [Fact]
    public async Task Assign_DuplicateRole_ReturnsError_AndDoesNotDoubleAudit()
    {
        var (roleId, targetUserId) = await SeedRoleAndUserAsync("Moderator-Duplicate");
        var client = CreateClient(userId: 10, role: "Admin", username: "admin");

        var first = await client.PostAsync($"/api/Role/{roleId}/assign/{targetUserId}", content: null);
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        var second = await client.PostAsync($"/api/Role/{roleId}/assign/{targetUserId}", content: null);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var count = await db.AuditLogs.CountAsync(a =>
            a.Action == AuditLogActions.RoleAssigned && a.TargetId == targetUserId);
        Assert.Equal(1, count);
    }

    private HttpClient CreateClient(int userId, string role, string? username = null)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("AdminTest");
        client.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
        client.DefaultRequestHeaders.Add("X-Test-Role", role);
        client.DefaultRequestHeaders.Add("X-Test-Username", username ?? $"user{userId}");
        return client;
    }

    private async Task<(int RoleId, int UserId)> SeedRoleAndUserAsync(string roleName)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (!await db.Users.AnyAsync(u => u.Id == 10))
        {
            db.Users.AddRange(
                new User { Id = 2, Username = "user", Email = "user@t.com", PasswordHash = "h" },
                new User { Id = 10, Username = "admin", Email = "admin@t.com", PasswordHash = "h" },
                new User { Id = 11, Username = "super", Email = "super@t.com", PasswordHash = "h" });
        }

        var targetUser = new User
        {
            Username = $"target-{Guid.NewGuid():N}"[..20],
            Email = $"{Guid.NewGuid():N}@t.com",
            PasswordHash = "h"
        };
        db.Users.Add(targetUser);

        var role = new Role { Name = $"{roleName}-{Guid.NewGuid():N}"[..20] };
        db.Roles.Add(role);

        await db.SaveChangesAsync();
        return (role.Id, targetUser.Id);
    }

    private async Task<int> CountAuditsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLogs.CountAsync();
    }
}
