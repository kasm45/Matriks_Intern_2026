using CryptoTracker.API.Data;
using CryptoTracker.API.DTOs;
using CryptoTracker.API.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace CryptoTracker.API.Services;

public partial class AuthService(AppDbContext db, IJwtService jwtService, ILogger<AuthService> logger) : IAuthService
{
    private const int MinPasswordLength = 8;
    private const int MaxUsernameLength = 50;
    private const int MaxEmailLength = 254;

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailShapeRegex();

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        ValidateRegisterInput(request);

        var username = request.Username.Trim();
        var email = request.Email.Trim();

        bool emailExists    = await db.Users.AnyAsync(u => u.Email    == email);
        bool usernameExists = await db.Users.AnyAsync(u => u.Username == username);

        if (emailExists)    throw new ArgumentException("Bu email zaten kullanımda.");
        if (usernameExists) throw new ArgumentException("Bu kullanıcı adı zaten kullanımda.");

        string passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var user = new User
        {
            Username     = username,
            Email        = email,
            PasswordHash = passwordHash,
            VirtualBalance = 10_000m,
            CreatedAt    = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var userRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == "User");
        if (userRole != null)
        {
            db.Set<UserRole>().Add(new UserRole { UserId = user.Id, RoleId = userRole.Id });
            await db.SaveChangesAsync();
        }

        var roles = await db.Set<UserRole>()
            .Where(ur => ur.UserId == user.Id)
            .Select(ur => ur.Role.Name)
            .ToListAsync();

        string token = jwtService.GenerateToken(user, roles);

        return new AuthResponse(token, user.Username, roles);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UsernameOrEmail) || string.IsNullOrWhiteSpace(request.Password))
            throw new ArgumentException("Kullanıcı adı/email ve şifre boş olamaz.");

        var usernameOrEmail = request.UsernameOrEmail.Trim();

        var user = await db.Users
            .Include(u => u.UserRoles)
                .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u =>
                u.Email    == usernameOrEmail ||
                u.Username == usernameOrEmail);

        // Same generic message for "no such user" and "wrong password" — avoids
        // confirming account existence to an unauthenticated caller.
        const string invalidCredentialsMessage = "Kullanıcı adı/email veya şifre hatalı.";

        if (user == null)
            throw new InvalidOperationException(invalidCredentialsMessage);

        bool valid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
        if (!valid)
            throw new InvalidOperationException(invalidCredentialsMessage);

        var roles = user.UserRoles.Select(ur => ur.Role.Name).ToList();

        string token = jwtService.GenerateToken(user, roles);

        return new AuthResponse(token, user.Username, roles);
    }

    public async Task<string> ForgotPasswordAsync(string email)
    {
        const string message = "Eğer bu e-posta kayıtlıysa şifre sıfırlama bağlantısı oluşturuldu.";

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim());
        if (user == null) return message;

        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

        var resetToken = new PasswordResetToken
        {
            UserId = user.Id,
            Token = token,
            ExpiresAt = DateTime.UtcNow.AddMinutes(30),
            IsUsed = false
        };

        db.PasswordResetTokens.Add(resetToken);
        await db.SaveChangesAsync();

        logger.LogInformation("Password reset token for {Email}: {Token}", user.Email, token);

        return message;
    }

    public async Task ResetPasswordAsync(string token, string newPassword)
    {
        var resetToken = await db.PasswordResetTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.Token == token);

        if (resetToken == null) throw new ArgumentException("Şifre sıfırlama tokenı geçersiz.");
        if (resetToken.IsUsed) throw new InvalidOperationException("Bu token daha önce kullanılmış.");
        if (resetToken.ExpiresAt <= DateTime.UtcNow) throw new InvalidOperationException("Tokenın süresi dolmuş.");
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < MinPasswordLength)
            throw new ArgumentException($"Şifre en az {MinPasswordLength} karakter olmalıdır.");

        if (BCrypt.Net.BCrypt.Verify(newPassword, resetToken.User.PasswordHash))throw new InvalidOperationException("Yeni şifre eski şifre ile aynı olamaz.");

        resetToken.User.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        resetToken.IsUsed = true;

        await db.SaveChangesAsync();
    }

    private static void ValidateRegisterInput(RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username))
            throw new ArgumentException("Kullanıcı adı boş olamaz.");

        if (request.Username.Trim().Length > MaxUsernameLength)
            throw new ArgumentException($"Kullanıcı adı en fazla {MaxUsernameLength} karakter olabilir.");

        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ArgumentException("Email boş olamaz.");

        var email = request.Email.Trim();
        if (email.Length > MaxEmailLength || !EmailShapeRegex().IsMatch(email))
            throw new ArgumentException("Geçerli bir email adresi giriniz.");

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < MinPasswordLength)
            throw new ArgumentException($"Şifre en az {MinPasswordLength} karakter olmalıdır.");
    }
}
