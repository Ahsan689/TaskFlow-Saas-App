namespace TaskFlow.Api.Constants;

/// <summary>
/// Named policies and health-check tags used when wiring the HTTP pipeline.
/// Kept as constants so they are never spelled as magic strings at the call sites.
/// </summary>
public static class ApiPolicies
{
    /// <summary>CORS policy applied to the whole API.</summary>
    public const string Cors = "DefaultCors";

    /// <summary>
    /// Stricter rate-limit policy, to be applied to auth/public endpoints once
    /// they exist (e.g. <c>[EnableRateLimiting(ApiPolicies.AuthRateLimit)]</c>).
    /// </summary>
    public const string AuthRateLimit = "auth";

    /// <summary>Health checks tagged for readiness (dependencies must be up).</summary>
    public const string ReadyTag = "ready";
}
