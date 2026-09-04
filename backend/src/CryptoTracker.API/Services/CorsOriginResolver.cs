namespace CryptoTracker.API.Services;

/// <summary>
/// Computes the CORS-allowed origins for the API. Pulled out of Program.cs so the
/// Development-fallback / fail-safe-when-unconfigured rules can be unit tested directly,
/// without depending on ASP.NET Core startup/configuration timing.
/// </summary>
public static class CorsOriginResolver
{
    /// <summary>The Create-React-App dev server origin, always allowed in Development.</summary>
    public const string LocalDevOrigin = "http://localhost:3000";

    /// <summary>
    /// Development always allows <see cref="LocalDevOrigin"/> in addition to whatever is
    /// configured. Outside Development, only explicitly configured origins are ever allowed —
    /// if none are configured, the result is empty, which the CORS policy in Program.cs
    /// treats as "no origin ever matches" (deny all cross-origin browser requests) rather
    /// than falling back to AllowAnyOrigin.
    /// </summary>
    public static string[] Resolve(IReadOnlyCollection<string>? configuredOrigins, bool isDevelopment)
    {
        var origins = configuredOrigins ?? [];

        return isDevelopment
            ? origins.Append(LocalDevOrigin).Distinct().ToArray()
            : origins.ToArray();
    }
}
