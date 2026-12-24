namespace TaskFlow.Application.Common;

/// <summary>
/// Custom JWT claim types used by TaskFlow. Kept as constants so the same string
/// is used when a token is issued and when it is read (no magic strings).
/// The user id uses the standard <see cref="System.Security.Claims.ClaimTypes.NameIdentifier"/>.
/// </summary>
public static class TaskFlowClaimTypes
{
    /// <summary>The user id — the standard JWT subject ("sub") claim.</summary>
    public const string Subject = "sub";

    /// <summary>The id of the tenant the token is scoped to.</summary>
    public const string TenantId = "tenant_id";

    /// <summary>The user's role within the token's tenant (a <c>TenantRole</c> name).</summary>
    public const string Role = "role";
}
