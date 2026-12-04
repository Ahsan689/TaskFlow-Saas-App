using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using Xunit;

namespace TaskFlow.Tests.Unit.Domain;

public class MembershipTests
{
    [Fact]
    public void Constructor_WithValidUser_SetsUserAndRole()
    {
        var userId = Guid.NewGuid();

        var membership = new Membership(userId, TenantRole.Admin);

        Assert.Equal(userId, membership.UserId);
        Assert.Equal(TenantRole.Admin, membership.Role);
    }

    [Fact]
    public void Constructor_WithEmptyUser_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => new Membership(Guid.Empty, TenantRole.Member));
    }

    [Fact]
    public void ChangeRole_UpdatesRole()
    {
        var membership = new Membership(Guid.NewGuid(), TenantRole.Member);

        membership.ChangeRole(TenantRole.Owner);

        Assert.Equal(TenantRole.Owner, membership.Role);
    }
}
