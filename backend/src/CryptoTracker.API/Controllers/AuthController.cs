using CryptoTracker.API.DTOs;
using CryptoTracker.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace CryptoTracker.API.Controllers;

/// <summary>
/// Registration, login, password reset, and profile self-service. Register/Login/
/// forgot-password/reset-password are unauthenticated and rate-limited (policy "auth",
/// see Program.cs) to reduce credential-stuffing/brute-force exposure.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController(IAuthService authService, IUserService userService) : ControllerBase
{
    /// <summary>Creates a new user account with the "User" role and a JWT for immediate login.</summary>
    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        => Ok(await authService.RegisterAsync(request));

    /// <summary>Authenticates by username or email and returns a JWT (8-hour lifetime).</summary>
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
        => Ok(await authService.LoginAsync(request));

    /// <summary>
    /// Requests a password reset token. Always returns the same generic message, whether or
    /// not the email is registered, to avoid confirming account existence.
    /// </summary>
    [EnableRateLimiting("auth")]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    => Ok(new { message = await authService.ForgotPasswordAsync(request.Email) });

    /// <summary>Consumes a single-use, time-limited reset token to set a new password.</summary>
    [EnableRateLimiting("auth")]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        await authService.ResetPasswordAsync(request.Token, request.NewPassword);
        return NoContent();
    }

    /// <summary>Returns the authenticated caller's own profile.</summary>
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return Ok(await userService.GetByIdAsync(userId));
    }

    [Authorize]
    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return Ok(await userService.UpdateProfileAsync(userId, request));
    }

    [Authorize]
    [HttpPut("me/password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await userService.ChangePasswordAsync(userId, request);
        return NoContent();
    }

    /// <summary>Admin/SuperAdmin only: lists all registered users.</summary>
    [Authorize(Roles = "Admin,SuperAdmin")]
    [HttpGet("users")]
    public async Task<IActionResult> GetAllUsers()
        => Ok(await userService.GetAllAsync());
}
