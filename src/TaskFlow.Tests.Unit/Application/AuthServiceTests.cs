using System.IdentityModel.Tokens.Jwt;
using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Domain.Enums;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

public class AuthServiceTests
{
    private static RegisterRequest ValidRegister(string email = "owner@acme.test") =>
        new(email, "Str0ngPassw0rd", "Acme Inc", "Acme Owner");

    [Fact]
    public async Task RegisterAsync_WithValidInput_CreatesTenantOwnerMembershipAndReturnsTokens()
    {
        using var h = new AuthTestHarness();

        var result = await h.Auth.RegisterAsync(ValidRegister());

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Tokens);
        Assert.False(string.IsNullOrWhiteSpace(result.Tokens!.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(result.Tokens.RefreshToken));

        // One tenant, one user, one Owner membership exist.
        var tenant = await h.Db.Tenants.SingleAsync();
        Assert.Equal(PlanType.Free, tenant.Plan);
        var membership = await h.Db.Memberships.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(TenantRole.Owner, membership.Role);
        Assert.Equal(tenant.Id, membership.TenantId);

        // The access token is scoped to the new tenant.
        var jwt = new JwtSecurityToken(result.Tokens.AccessToken);
        Assert.Equal(tenant.Id.ToString(), jwt.Claims.Single(c => c.Type == TaskFlowClaimTypes.TenantId).Value);
        Assert.Equal(nameof(TenantRole.Owner), jwt.Claims.Single(c => c.Type == TaskFlowClaimTypes.Role).Value);

        // The refresh token is stored hashed, never raw.
        var stored = await h.Db.RefreshTokens.SingleAsync();
        Assert.Equal(h.Tokens.Hash(result.Tokens.RefreshToken), stored.TokenHash);
        Assert.NotEqual(result.Tokens.RefreshToken, stored.TokenHash);
    }

    [Fact]
    public async Task RegisterAsync_WithDuplicateEmail_FailsWithEmailInUse()
    {
        using var h = new AuthTestHarness();
        await h.Auth.RegisterAsync(ValidRegister("dup@acme.test"));

        var second = await h.Auth.RegisterAsync(ValidRegister("dup@acme.test"));

        Assert.False(second.Succeeded);
        Assert.Equal(AuthError.EmailInUse, second.Error);
        Assert.Equal(1, await h.Db.Tenants.CountAsync()); // no second tenant created
    }

    [Fact]
    public async Task LoginAsync_WithCorrectPassword_ReturnsTokensScopedToTenant()
    {
        using var h = new AuthTestHarness();
        await h.Auth.RegisterAsync(ValidRegister());
        var tenant = await h.Db.Tenants.SingleAsync();

        var login = await h.Auth.LoginAsync(new LoginRequest("owner@acme.test", "Str0ngPassw0rd"));

        Assert.True(login.Succeeded);
        var jwt = new JwtSecurityToken(login.Tokens!.AccessToken);
        Assert.Equal(tenant.Id.ToString(), jwt.Claims.Single(c => c.Type == TaskFlowClaimTypes.TenantId).Value);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_FailsWithInvalidCredentials()
    {
        using var h = new AuthTestHarness();
        await h.Auth.RegisterAsync(ValidRegister());

        var login = await h.Auth.LoginAsync(new LoginRequest("owner@acme.test", "WrongPassword1"));

        Assert.False(login.Succeeded);
        Assert.Equal(AuthError.InvalidCredentials, login.Error);
    }

    [Fact]
    public async Task LoginAsync_AfterFiveFailures_LocksTheAccountOut()
    {
        using var h = new AuthTestHarness();
        await h.Auth.RegisterAsync(ValidRegister());

        for (var i = 0; i < 5; i++)
        {
            await h.Auth.LoginAsync(new LoginRequest("owner@acme.test", "WrongPassword1"));
        }

        // Even the correct password now returns LockedOut.
        var login = await h.Auth.LoginAsync(new LoginRequest("owner@acme.test", "Str0ngPassw0rd"));

        Assert.False(login.Succeeded);
        Assert.Equal(AuthError.LockedOut, login.Error);
    }

    [Fact]
    public async Task RefreshAsync_WithValidToken_RotatesAndInvalidatesTheOldToken()
    {
        using var h = new AuthTestHarness();
        var registered = await h.Auth.RegisterAsync(ValidRegister());
        var oldRefresh = registered.Tokens!.RefreshToken;

        var refreshed = await h.Auth.RefreshAsync(oldRefresh);

        Assert.True(refreshed.Succeeded);
        Assert.NotEqual(oldRefresh, refreshed.Tokens!.RefreshToken);

        // The old token is now revoked: using it again fails.
        var reuse = await h.Auth.RefreshAsync(oldRefresh);
        Assert.False(reuse.Succeeded);
        Assert.Equal(AuthError.InvalidRefreshToken, reuse.Error);
    }

    [Fact]
    public async Task RefreshAsync_ReusingRotatedToken_RevokesAllOfTheUsersActiveTokens()
    {
        using var h = new AuthTestHarness();
        var registered = await h.Auth.RegisterAsync(ValidRegister());
        var oldRefresh = registered.Tokens!.RefreshToken;

        var refreshed = await h.Auth.RefreshAsync(oldRefresh); // rotates; new token issued
        var newRefresh = refreshed.Tokens!.RefreshToken;

        // Replaying the already-rotated old token trips reuse detection.
        await h.Auth.RefreshAsync(oldRefresh);

        // As a precaution, the freshly issued token is revoked too.
        var afterReuse = await h.Auth.RefreshAsync(newRefresh);
        Assert.False(afterReuse.Succeeded);
        Assert.Equal(AuthError.InvalidRefreshToken, afterReuse.Error);
    }

    [Fact]
    public async Task LogoutAsync_RevokesTheRefreshToken()
    {
        using var h = new AuthTestHarness();
        var registered = await h.Auth.RegisterAsync(ValidRegister());
        var refresh = registered.Tokens!.RefreshToken;

        await h.Auth.LogoutAsync(refresh);

        var afterLogout = await h.Auth.RefreshAsync(refresh);
        Assert.False(afterLogout.Succeeded);
        Assert.Equal(AuthError.InvalidRefreshToken, afterLogout.Error);
    }
}
