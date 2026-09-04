using CryptoTracker.API.Data;
using Microsoft.EntityFrameworkCore;

namespace CryptoTracker.API.Tests;

/// <summary>
/// Regression coverage for the hardening pass: a fixed admin/Admin123! account must no
/// longer be silently created outside Development. Roles must always be seeded (the
/// application depends on them for role-based authorization to function at all).
/// </summary>
public class DataSeederTests
{
    [Fact]
    public async Task Development_SeedsDocumentedDefaultAdmin()
    {
        await using var db = CreateDb();

        await DataSeeder.SeedAsync(db, isDevelopment: true);

        var admin = await db.Users.SingleOrDefaultAsync(u => u.Username == "admin");
        Assert.NotNull(admin);
        Assert.True(BCrypt.Net.BCrypt.Verify("Admin123!", admin!.PasswordHash));
    }

    [Fact]
    public async Task NonDevelopment_WithoutSeedOptions_SeedsNoAdmin_ButSeedsRoles()
    {
        await using var db = CreateDb();

        await DataSeeder.SeedAsync(db, isDevelopment: false, adminSeedOptions: null);

        Assert.Empty(db.Users);
        Assert.True(await db.Roles.AnyAsync(r => r.Name == "Admin"));
        Assert.True(await db.Roles.AnyAsync(r => r.Name == "User"));
    }

    [Fact]
    public async Task NonDevelopment_WithIncompleteSeedOptions_SeedsNoAdmin()
    {
        await using var db = CreateDb();
        var options = new AdminSeedOptions { Username = "prodadmin", Email = "admin@company.com" }; // no password

        await DataSeeder.SeedAsync(db, isDevelopment: false, options);

        Assert.Empty(db.Users);
    }

    [Fact]
    public async Task NonDevelopment_WithWeakPassword_SeedsNoAdmin()
    {
        await using var db = CreateDb();
        var options = new AdminSeedOptions
        {
            Username = "prodadmin",
            Email = "admin@company.com",
            Password = "short"
        };

        await DataSeeder.SeedAsync(db, isDevelopment: false, options);

        Assert.Empty(db.Users);
    }

    [Fact]
    public async Task NonDevelopment_WithValidSeedOptions_SeedsConfiguredAdmin_NotDefaultCredentials()
    {
        await using var db = CreateDb();
        var options = new AdminSeedOptions
        {
            Username = "prodadmin",
            Email = "admin@company.com",
            Password = "a-strong-unique-password"
        };

        await DataSeeder.SeedAsync(db, isDevelopment: false, options);

        var admin = await db.Users.SingleOrDefaultAsync(u => u.Username == "prodadmin");
        Assert.NotNull(admin);
        Assert.True(BCrypt.Net.BCrypt.Verify("a-strong-unique-password", admin!.PasswordHash));

        // The well-known dev credentials must never exist in a non-Development environment.
        Assert.False(await db.Users.AnyAsync(u => u.Username == "admin"));
    }

    [Fact]
    public async Task NonDevelopment_RunningTwice_DoesNotDuplicateOrOverwriteAdmin()
    {
        await using var db = CreateDb();
        var options = new AdminSeedOptions
        {
            Username = "prodadmin",
            Email = "admin@company.com",
            Password = "a-strong-unique-password"
        };

        await DataSeeder.SeedAsync(db, isDevelopment: false, options);
        await DataSeeder.SeedAsync(db, isDevelopment: false, options);

        Assert.Equal(1, await db.Users.CountAsync(u => u.Username == "prodadmin"));
    }

    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }
}
