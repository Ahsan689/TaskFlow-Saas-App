using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Application.Features.Members;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;
using TaskFlow.Infrastructure.Identity;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

/// <summary>
/// Unit tests for <see cref="MemberService"/> against a real <c>UserManager</c>
/// backed by the EF Core in-memory provider (via <see cref="AuthTestHarness"/>).
/// These cover the business rules: the plan's user limit, tenant-scoped reads and
/// writes, the Owner-is-immutable rule, and the no-acting-on-yourself rule.
/// </summary>
public class MemberServiceTests
{
    private const string Password = "Str0ngPass1";

    private static MemberService CreateSut(AuthTestHarness h) =>
        new(h.Users, h.Db, h.TenantContext, NullLogger<MemberService>.Instance);

    /// <summary>
    /// Registers a brand-new org and makes its Owner the current caller. Returns the
    /// tenant id and the owner's user id.
    /// </summary>
    private static async Task<(Guid TenantId, Guid OwnerId)> GivenOwnerTenantAsync(
        AuthTestHarness h, string ownerEmail = "owner@acme.test")
    {
        // Registration must run with no ambient tenant, as it does in production.
        // Otherwise the save interceptor would stamp the new owner's membership with
        // the *previous* tenant (relevant when a test seeds a second tenant).
        h.TenantContext.TenantId = null;
        h.TenantContext.UserId = null;

        await h.Auth.RegisterAsync(new RegisterRequest(ownerEmail, Password, "Acme Inc", "Acme Owner"));

        var user = await h.Users.FindByEmailAsync(ownerEmail);
        var membership = await h.Db.Memberships.IgnoreQueryFilters()
            .SingleAsync(m => m.UserId == user!.Id);

        h.TenantContext.TenantId = membership.TenantId;
        h.TenantContext.UserId = user!.Id;
        return (membership.TenantId, user.Id);
    }

    private static AddMemberRequest NewMember(
        string email, TenantRole role = TenantRole.Member) =>
        new(email, Password, "A Member", role);

    [Fact]
    public async Task AddAsync_WithValidInput_AddsMemberToCurrentTenant()
    {
        using var h = new AuthTestHarness();
        var (tenantId, _) = await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);

        var result = await sut.AddAsync(NewMember("dev@acme.test", TenantRole.Member));

        Assert.True(result.Succeeded);
        Assert.Equal("dev@acme.test", result.Member!.Email);
        Assert.Equal(nameof(TenantRole.Member), result.Member.Role);

        // The membership belongs to the current tenant (stamped by the interceptor).
        var added = await h.Db.Memberships.SingleAsync(m => m.UserId == result.Member.UserId);
        Assert.Equal(tenantId, added.TenantId);
        Assert.Equal(TenantRole.Member, added.Role);
    }

    [Fact]
    public async Task AddAsync_WithDuplicateEmail_FailsWithEmailInUse()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h, "owner@acme.test");
        var sut = CreateSut(h);

        // The owner's email is already taken.
        var result = await sut.AddAsync(NewMember("owner@acme.test"));

        Assert.False(result.Succeeded);
        Assert.Equal(MemberError.EmailInUse, result.Error);
    }

    [Fact]
    public async Task AddAsync_WithWeakPassword_FailsWithWeakPassword()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);

        var result = await sut.AddAsync(new AddMemberRequest("weak@acme.test", "short", null, TenantRole.Member));

        Assert.False(result.Succeeded);
        Assert.Equal(MemberError.WeakPassword, result.Error);
        Assert.Empty(await h.Db.Memberships.Where(m => m.Role == TenantRole.Member).ToListAsync());
    }

    [Fact]
    public async Task AddAsync_WhenFreePlanUserLimitReached_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h); // owner = member #1 of 5 allowed on Free
        var sut = CreateSut(h);

        // Fill the remaining four slots.
        for (var i = 0; i < 4; i++)
        {
            var ok = await sut.AddAsync(NewMember($"member{i}@acme.test"));
            Assert.True(ok.Succeeded);
        }

        await Assert.ThrowsAsync<DomainException>(
            () => sut.AddAsync(NewMember("one-too-many@acme.test")));

        Assert.Equal(5, await h.Db.Memberships.CountAsync());
    }

    [Fact]
    public async Task AddAsync_WithOwnerRole_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);

        await Assert.ThrowsAsync<DomainException>(
            () => sut.AddAsync(NewMember("second-owner@acme.test", TenantRole.Owner)));
    }

    [Fact]
    public async Task ListAsync_ReturnsOnlyCurrentTenantsMembers_OrderedByEmail()
    {
        using var h = new AuthTestHarness();

        // Tenant B has its own owner, which must never appear for tenant A.
        await GivenOwnerTenantAsync(h, "ownerB@other.test");

        // Switch to tenant A and add a member.
        await GivenOwnerTenantAsync(h, "ownerA@acme.test");
        var sut = CreateSut(h);
        await sut.AddAsync(NewMember("zeta@acme.test"));

        var members = await sut.ListAsync();

        Assert.Equal(new[] { "ownerA@acme.test", "zeta@acme.test" }, members.Select(m => m.Email));
        Assert.DoesNotContain(members, m => m.Email == "ownerB@other.test");
    }

    [Fact]
    public async Task ChangeRoleAsync_ForOwnTenantsMember_ChangesTheRole()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);
        var added = (await sut.AddAsync(NewMember("dev@acme.test", TenantRole.Member))).Member!;

        var updated = await sut.ChangeRoleAsync(added.UserId, new UpdateMemberRoleRequest(TenantRole.Admin));

        Assert.NotNull(updated);
        Assert.Equal(nameof(TenantRole.Admin), updated!.Role);
    }

    [Fact]
    public async Task ChangeRoleAsync_ForUnknownMember_ReturnsNull()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);

        var updated = await sut.ChangeRoleAsync(Guid.NewGuid(), new UpdateMemberRoleRequest(TenantRole.Admin));

        Assert.Null(updated);
    }

    [Fact]
    public async Task ChangeRoleAsync_ForTheOwner_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        var (_, ownerId) = await GivenOwnerTenantAsync(h);
        // Act as a different admin so the Owner guard (not the self guard) is what trips.
        h.TenantContext.UserId = Guid.NewGuid();
        var sut = CreateSut(h);

        await Assert.ThrowsAsync<DomainException>(
            () => sut.ChangeRoleAsync(ownerId, new UpdateMemberRoleRequest(TenantRole.Admin)));
    }

    [Fact]
    public async Task ChangeRoleAsync_ForYourself_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);
        var added = (await sut.AddAsync(NewMember("dev@acme.test", TenantRole.Member))).Member!;

        // Become that member, then try to change our own role.
        h.TenantContext.UserId = added.UserId;

        await Assert.ThrowsAsync<DomainException>(
            () => sut.ChangeRoleAsync(added.UserId, new UpdateMemberRoleRequest(TenantRole.Admin)));
    }

    [Fact]
    public async Task ChangeRoleAsync_ToOwnerRole_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);
        var added = (await sut.AddAsync(NewMember("dev@acme.test", TenantRole.Member))).Member!;

        await Assert.ThrowsAsync<DomainException>(
            () => sut.ChangeRoleAsync(added.UserId, new UpdateMemberRoleRequest(TenantRole.Owner)));
    }

    [Fact]
    public async Task ChangeRoleAsync_ForAnotherTenantsMember_ReturnsNull()
    {
        using var h = new AuthTestHarness();
        var (_, bOwnerId) = await GivenOwnerTenantAsync(h, "ownerB@other.test");

        await GivenOwnerTenantAsync(h, "ownerA@acme.test"); // now acting as tenant A
        var sut = CreateSut(h);

        var updated = await sut.ChangeRoleAsync(bOwnerId, new UpdateMemberRoleRequest(TenantRole.Admin));

        Assert.Null(updated);
    }

    [Fact]
    public async Task RemoveAsync_ForOwnTenantsMember_RemovesMembershipButKeepsUser()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);
        var added = (await sut.AddAsync(NewMember("dev@acme.test", TenantRole.Member))).Member!;

        var removed = await sut.RemoveAsync(added.UserId);

        Assert.True(removed);
        Assert.False(await h.Db.Memberships.AnyAsync(m => m.UserId == added.UserId));
        // The user account itself is left intact (a user can belong to other tenants).
        Assert.NotNull(await h.Users.FindByIdAsync(added.UserId.ToString()));
    }

    [Fact]
    public async Task RemoveAsync_ForUnknownMember_ReturnsFalse()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);

        Assert.False(await sut.RemoveAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task RemoveAsync_ForTheOwner_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        var (_, ownerId) = await GivenOwnerTenantAsync(h);
        h.TenantContext.UserId = Guid.NewGuid(); // act as a different admin
        var sut = CreateSut(h);

        await Assert.ThrowsAsync<DomainException>(() => sut.RemoveAsync(ownerId));
    }

    [Fact]
    public async Task RemoveAsync_ForYourself_ThrowsDomainException()
    {
        using var h = new AuthTestHarness();
        await GivenOwnerTenantAsync(h);
        var sut = CreateSut(h);
        var added = (await sut.AddAsync(NewMember("dev@acme.test", TenantRole.Member))).Member!;
        h.TenantContext.UserId = added.UserId;

        await Assert.ThrowsAsync<DomainException>(() => sut.RemoveAsync(added.UserId));
    }

    [Fact]
    public async Task RemoveAsync_ForAnotherTenantsMember_ReturnsFalse()
    {
        using var h = new AuthTestHarness();
        var (_, bOwnerId) = await GivenOwnerTenantAsync(h, "ownerB@other.test");

        await GivenOwnerTenantAsync(h, "ownerA@acme.test");
        var sut = CreateSut(h);

        Assert.False(await sut.RemoveAsync(bOwnerId));
    }
}
