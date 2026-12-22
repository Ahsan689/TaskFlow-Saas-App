using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Tests.Integration.Fixtures;

/// <summary>
/// An <see cref="ITenantContext"/> whose values a test sets directly, so a test
/// can act "as tenant A" or "as tenant B" (or anonymously, with both null).
/// This stands in for <c>HttpTenantContext</c>, which reads the same values from
/// JWT claims in a real request.
/// </summary>
internal sealed class TestTenantContext : ITenantContext
{
    public Guid? TenantId { get; set; }
    public Guid? UserId { get; set; }
}
