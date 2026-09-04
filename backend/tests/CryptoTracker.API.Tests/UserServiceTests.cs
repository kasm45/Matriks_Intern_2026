using CryptoTracker.API.Data;
using CryptoTracker.API.DTOs;
using CryptoTracker.API.Models;
using CryptoTracker.API.Services;
using Microsoft.EntityFrameworkCore;

namespace CryptoTracker.API.Tests;

/// <summary>
/// Regression coverage: UserService previously threw bare System.Exception for
/// "not found" / "duplicate" / "wrong password", which the global error handler maps
/// to an unmapped 500 instead of 404/400. Also pins the new minimum password length
/// check on ChangePasswordAsync.
/// </summary>
public class UserServiceTests
{
    [Fact]
    public async Task GetById_UnknownUser_ThrowsKeyNotFoundException()
    {
        var service = CreateService(out _);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.GetByIdAsync(999));
    }

    [Fact]
    public async Task ChangePassword_WrongCurrentPassword_ThrowsArgumentException()
    {
        var service = CreateService(out var db);
        var user = new User
        {
            Username = "u1",
            Email = "u1@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Correct123")
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("WrongPass1", "NewPassword1")));
    }

    [Fact]
    public async Task ChangePassword_WeakNewPassword_ThrowsArgumentException()
    {
        var service = CreateService(out var db);
        var user = new User
        {
            Username = "u2",
            Email = "u2@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Correct123")
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("Correct123", "short")));
    }

    [Fact]
    public async Task ChangePassword_ValidRequest_Succeeds()
    {
        var service = CreateService(out var db);
        var user = new User
        {
            Username = "u3",
            Email = "u3@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Correct123")
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await service.ChangePasswordAsync(user.Id, new ChangePasswordRequest("Correct123", "NewPassword1"));

        var reloaded = await db.Users.SingleAsync(u => u.Id == user.Id);
        Assert.True(BCrypt.Net.BCrypt.Verify("NewPassword1", reloaded.PasswordHash));
    }

    [Fact]
    public async Task UpdateProfile_DuplicateUsername_ThrowsArgumentException()
    {
        var service = CreateService(out var db);
        db.Users.AddRange(
            new User { Username = "taken", Email = "taken@test.com", PasswordHash = "h" },
            new User { Username = "me", Email = "me@test.com", PasswordHash = "h" });
        await db.SaveChangesAsync();
        var me = await db.Users.SingleAsync(u => u.Username == "me");

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateProfileAsync(me.Id, new UpdateProfileRequest("taken", null)));
    }

    private static UserService CreateService(out AppDbContext db)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        db = new AppDbContext(options);
        return new UserService(db);
    }
}
