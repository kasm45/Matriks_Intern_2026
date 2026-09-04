using CryptoTracker.API.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CryptoTracker.API.Data;

/// <summary>
/// Configuration for seeding a non-Development administrator account. Bind from the
/// "Seed:Admin" configuration section (e.g. Seed__Admin__Username / __Email / __Password
/// environment variables). All three values are required; the password must be at least
/// <see cref="DataSeeder.MinAdminPasswordLength"/> characters. Never commit real values —
/// this is intended to be supplied via environment variables or a secret store at deploy time.
/// </summary>
public sealed class AdminSeedOptions
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? Password { get; set; }
}

public static class DataSeeder
{
    public const int MinAdminPasswordLength = 12;

    private const string DevAdminUsername = "admin";
    private const string DevAdminEmail = "admin@cryptotracker.dev";
    private const string DevAdminPassword = "Admin123!";

    private static readonly string[] DefaultRoles =
        ["SuperAdmin", "Admin", "Moderator", "PremiumUser", "User"];

    /// <summary>
    /// Seeds baseline roles (always) and, depending on environment, an initial administrator:
    /// - Development: seeds the documented local-only admin/Admin123! account (unchanged behavior).
    /// - Non-Development: seeds an admin ONLY if <paramref name="adminSeedOptions"/> supplies a
    ///   complete, sufficiently strong username/email/password. Otherwise no default admin is
    ///   created — the deployment starts with zero administrators until one is provisioned
    ///   out-of-band (see README "Known Limitations").
    /// </summary>
    public static async Task SeedAsync(
        AppDbContext db,
        bool isDevelopment,
        AdminSeedOptions? adminSeedOptions = null,
        ILogger? logger = null)
    {
        foreach (var roleName in DefaultRoles)
        {
            if (!await db.Roles.AnyAsync(r => r.Name == roleName))
                db.Roles.Add(new Role { Name = roleName });
        }

        await db.SaveChangesAsync();

        if (isDevelopment)
        {
            await SeedDevAdminAsync(db);
            return;
        }

        if (!TryValidateAdminSeedOptions(adminSeedOptions, out var username, out var email, out var password, out var validationError))
        {
            logger?.LogWarning(
                "No administrator account was seeded: {Reason}. Configure Seed:Admin:Username / " +
                "Seed:Admin:Email / Seed:Admin:Password (env vars Seed__Admin__Username etc.) " +
                "before first run, or provision an admin out-of-band.",
                validationError);
            return;
        }

        await SeedConfiguredAdminAsync(db, username!, email!, password!, logger);
    }

    private static async Task SeedDevAdminAsync(AppDbContext db)
    {
        if (!await db.Users.AnyAsync(u => u.Username == DevAdminUsername))
        {
            var admin = new User
            {
                Username       = DevAdminUsername,
                Email          = DevAdminEmail,
                PasswordHash   = BCrypt.Net.BCrypt.HashPassword(DevAdminPassword),
                VirtualBalance = 10_000m
            };

            db.Users.Add(admin);
            await db.SaveChangesAsync();

            await AssignRolesAsync(db, admin, "Admin", "User");
        }
        else
        {
            // Reconcile a pre-existing local dev DB created before VirtualBalance had a default.
            var existingAdmin = await db.Users.FirstAsync(u => u.Username == DevAdminUsername);
            if (existingAdmin.VirtualBalance == 0)
            {
                existingAdmin.VirtualBalance = 10_000m;
                await db.SaveChangesAsync();
            }
        }
    }

    private static async Task SeedConfiguredAdminAsync(
        AppDbContext db, string username, string email, string password, ILogger? logger)
    {
        if (await db.Users.AnyAsync(u => u.Username == username || u.Email == email))
        {
            // Already provisioned on a prior run; never overwrite an existing account/password.
            return;
        }

        var admin = new User
        {
            Username       = username,
            Email          = email,
            PasswordHash   = BCrypt.Net.BCrypt.HashPassword(password),
            VirtualBalance = 10_000m
        };

        db.Users.Add(admin);
        await db.SaveChangesAsync();

        await AssignRolesAsync(db, admin, "Admin", "User");

        logger?.LogInformation(
            "Seeded configured administrator account {Username} from Seed:Admin configuration.",
            username);
    }

    private static async Task AssignRolesAsync(AppDbContext db, User user, params string[] roleNames)
    {
        foreach (var roleName in roleNames)
        {
            var role = await db.Roles.FirstOrDefaultAsync(r => r.Name == roleName);
            if (role is null)
                continue;

            db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
        }

        await db.SaveChangesAsync();
    }

    private static bool TryValidateAdminSeedOptions(
        AdminSeedOptions? options,
        out string? username,
        out string? email,
        out string? password,
        out string error)
    {
        username = options?.Username?.Trim();
        email = options?.Email?.Trim();
        password = options?.Password;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            error = "Seed:Admin:Username/Email/Password were not fully configured";
            return false;
        }

        if (password.Length < MinAdminPasswordLength)
        {
            error = $"Seed:Admin:Password is shorter than the required {MinAdminPasswordLength} characters";
            return false;
        }

        return true;
    }
}
