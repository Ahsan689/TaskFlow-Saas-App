namespace TaskFlow.Application.Features.Members;

/// <summary>
/// The shape of a tenant member as the API returns it: the link between a user and
/// the current tenant (a <c>Membership</c>) plus the user's identity fields (email,
/// display name) read from ASP.NET Identity.
///
/// <para>
/// <c>TenantId</c> is intentionally omitted — it is always the caller's own tenant,
/// implied by the token, and never the client's business. The role is returned as a
/// string (e.g. "Admin") so clients are not coupled to the enum's numeric values.
/// </para>
/// </summary>
public sealed record MemberDto(
    Guid UserId,
    string Email,
    string? DisplayName,
    string Role);
