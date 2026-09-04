using CryptoTracker.API.DTOs;

namespace CryptoTracker.API.Services;

public interface IAuditLogService
{
    Task<IReadOnlyList<AuditLogResponse>> GetAsync(
        DateTime? from,
        DateTime? to,
        bool ascending,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Records one administrative action. <paramref name="details"/> must never contain
    /// passwords, JWTs, API keys, or other sensitive payload data — callers are responsible
    /// for passing only sanitized, human-readable context.
    /// </summary>
    Task LogAsync(
        int actorUserId,
        string action,
        int targetId,
        string? details,
        CancellationToken cancellationToken = default);
}
