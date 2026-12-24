using Microsoft.AspNetCore.Identity;

namespace TaskFlow.Infrastructure.Identity;

/// <summary>
/// The application's user, stored by ASP.NET Core Identity. Lives in the
/// Infrastructure layer because it is an Identity concern — the Domain stays free
/// of any Identity dependency and references a user only by its <see cref="Guid"/>
/// (see <c>Membership.UserId</c>).
///
/// <para>
/// A user is <b>not</b> tenant-owned: the same person can belong to several
/// tenants, each link expressed by a <c>Membership</c>. So this type carries no
/// <c>TenantId</c> and is not covered by the tenant query filter.
/// </para>
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>Optional display name shown in the UI; the login identifier is the email.</summary>
    public string? DisplayName { get; set; }
}
