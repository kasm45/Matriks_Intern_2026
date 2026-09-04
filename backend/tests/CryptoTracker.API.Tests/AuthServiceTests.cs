using CryptoTracker.API.Data;
using CryptoTracker.API.DTOs;
using CryptoTracker.API.Models;
using CryptoTracker.API.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace CryptoTracker.API.Tests;

/// <summary>
/// Regression coverage for the hardening pass: Register/Login previously accepted
/// empty/malformed input and returned unmapped 500s for expected failures (duplicate
/// email, wrong password) because they threw bare System.Exception. These tests pin
/// the corrected 400-mappable exception types and the new input validation.
/// </summary>
public class AuthServiceTests
{
    [Theory]
    [InlineData("", "user@test.com", "Password123")]
    [InlineData("   ", "user@test.com", "Password123")]
    public async Task Register_RejectsEmptyUsername(string username, string email, string password)
    {
        var service = CreateService(out _);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest(username, email, password)));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    [InlineData("nodomain@nodot")]
    public async Task Register_RejectsMalformedEmail(string email)
    {
        var service = CreateService(out _);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest("validuser", email, "Password123")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("short1")]
    public async Task Register_RejectsWeakPassword(string password)
    {
        var service = CreateService(out _);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest("validuser", "valid@test.com", password)));
    }

    [Fact]
    public async Task Register_DuplicateEmail_ThrowsArgumentException_Not500()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User { Username = "existing", Email = "dup@test.com", PasswordHash = "h" });
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterAsync(new RegisterRequest("newuser", "dup@test.com", "Password123")));
    }

    [Fact]
    public async Task Register_Succeeds_WithValidInput()
    {
        var service = CreateService(out _);

        var result = await service.RegisterAsync(new RegisterRequest("gooduser", "good@test.com", "Password123"));

        Assert.Equal("gooduser", result.Username);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
    }

    [Fact]
    public async Task Login_UnknownUser_ThrowsInvalidOperationException_Not500()
    {
        var service = CreateService(out _);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync(new LoginRequest("nouser", "whatever123")));

        Assert.DoesNotContain("bulunamadı", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsInvalidOperationException_WithSameGenericMessage()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User
        {
            Username = "loginuser",
            Email = "login@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("CorrectPass1")
        });
        await db.SaveChangesAsync();

        var unknownUserEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync(new LoginRequest("doesnotexist", "whatever123")));

        var wrongPasswordEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.LoginAsync(new LoginRequest("loginuser", "WrongPass1")));

        // Anti-enumeration: identical message whether the account exists or not.
        Assert.Equal(unknownUserEx.Message, wrongPasswordEx.Message);
    }

    [Fact]
    public async Task Login_EmptyCredentials_ThrowsArgumentException()
    {
        var service = CreateService(out _);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.LoginAsync(new LoginRequest("", "")));
    }

    [Fact]
    public async Task Login_Succeeds_WithCorrectPassword()
    {
        var service = CreateService(out var db);
        db.Users.Add(new User
        {
            Username = "gooduser2",
            Email = "gooduser2@test.com",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("CorrectPass1")
        });
        await db.SaveChangesAsync();

        var result = await service.LoginAsync(new LoginRequest("gooduser2", "CorrectPass1"));

        Assert.Equal("gooduser2", result.Username);
    }

    private static AuthService CreateService(out AppDbContext db)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        db = new AppDbContext(options);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "test-secret-key-at-least-32-characters-long",
                ["Jwt:Issuer"] = "TestIssuer",
                ["Jwt:Audience"] = "TestAudience"
            })
            .Build();

        var jwtService = new JwtService(config);
        return new AuthService(db, jwtService, NullLogger<AuthService>.Instance);
    }
}
