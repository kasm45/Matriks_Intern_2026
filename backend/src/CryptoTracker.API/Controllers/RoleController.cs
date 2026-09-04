using System.Security.Claims;
using CryptoTracker.API.DTOs;
using CryptoTracker.API.Models;
using CryptoTracker.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CryptoTracker.API.Controllers;

/// <summary>
/// Role management for administrators: listing/creating roles and assigning/removing
/// roles on users. Assign/Remove actions are recorded in the administrative audit log.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,SuperAdmin")]
public class RoleController(IRoleService roleService, IAuditLogService auditLogService) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await roleService.GetAllAsync());

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateRoleRequest request)
        => Ok(await roleService.CreateAsync(request));

    [HttpPost("{roleId}/assign/{userId}")]
    public async Task<IActionResult> Assign(int roleId, int userId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var actorUserId))
            return Unauthorized(new { error = "Geçersiz kullanıcı kimliği." });

        await roleService.AssignRoleAsync(userId, roleId);

        await auditLogService.LogAsync(
            actorUserId,
            AuditLogActions.RoleAssigned,
            targetId: userId,
            details: $"RoleId={roleId} assigned to UserId={userId}.",
            cancellationToken);

        return NoContent();
    }

    [HttpDelete("{roleId}/remove/{userId}")]
    public async Task<IActionResult> Remove(int roleId, int userId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var actorUserId))
            return Unauthorized(new { error = "Geçersiz kullanıcı kimliği." });

        await roleService.RemoveRoleAsync(userId, roleId);

        await auditLogService.LogAsync(
            actorUserId,
            AuditLogActions.RoleRemoved,
            targetId: userId,
            details: $"RoleId={roleId} removed from UserId={userId}.",
            cancellationToken);

        return NoContent();
    }

    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetUserRoles(int userId)
        => Ok(await roleService.GetUserRolesAsync(userId));

    private bool TryGetUserId(out int userId)
    {
        var claim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(claim, out userId);
    }
}
