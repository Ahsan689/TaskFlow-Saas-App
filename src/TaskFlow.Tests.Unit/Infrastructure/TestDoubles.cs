using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Tests.Unit.Infrastructure;

/// <summary>A tenant context whose values the test sets directly.</summary>
internal sealed class FakeTenantContext : ITenantContext
{
    public Guid? TenantId { get; set; }
    public Guid? UserId { get; set; }
}

/// <summary>A clock the test controls; mutable so updates can happen "later".</summary>
internal sealed class TestTimeProvider : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; }

    public TestTimeProvider(DateTimeOffset utcNow) => UtcNow = utcNow;

    public override DateTimeOffset GetUtcNow() => UtcNow;
}
