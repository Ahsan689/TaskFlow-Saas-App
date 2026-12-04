using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using Xunit;

namespace TaskFlow.Tests.Unit.Domain;

public class TenantTests
{
    [Fact]
    public void Constructor_WithoutPlan_DefaultsToFree()
    {
        var tenant = new Tenant("Acme Inc.");

        Assert.Equal("Acme Inc.", tenant.Name);
        Assert.Equal(PlanType.Free, tenant.Plan);
    }

    [Fact]
    public void Constructor_WithBlankName_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => new Tenant("  "));
    }

    [Fact]
    public void ChangePlan_UpdatesPlan()
    {
        var tenant = new Tenant("Acme Inc.");

        tenant.ChangePlan(PlanType.Pro);

        Assert.Equal(PlanType.Pro, tenant.Plan);
    }
}
