using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Identity;
using TaskFlow.Tests.Unit.Infrastructure;
using Xunit;

namespace TaskFlow.Tests.Unit.Application;

public class TokenServiceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private const string ValidKey = "super-secret-test-signing-key-which-is-long-enough-123";

    private static TokenService CreateSut(TimeProvider? time = null) =>
        new(Options.Create(new JwtSettings
        {
            Issuer = "taskflow-test",
            Audience = "taskflow-test",
            SigningKey = ValidKey,
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        }), time ?? new TestTimeProvider(Now));

    [Fact]
    public void CreateAccessToken_IncludesUserTenantRoleAndEmailClaims()
    {
        var sut = CreateSut();
        var userId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();

        var result = sut.CreateAccessToken(userId, "owner@acme.test", tenantId, TenantRole.Owner);

        var jwt = new JwtSecurityToken(result.Token);
        Assert.Equal(userId.ToString(), jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("owner@acme.test", jwt.Claims.Single(c => c.Type == JwtRegisteredClaimNames.Email).Value);
        Assert.Equal(tenantId.ToString(), jwt.Claims.Single(c => c.Type == TaskFlowClaimTypes.TenantId).Value);
        Assert.Equal(nameof(TenantRole.Owner), jwt.Claims.Single(c => c.Type == TaskFlowClaimTypes.Role).Value);
        Assert.Contains(jwt.Claims, c => c.Type == JwtRegisteredClaimNames.Jti);
    }

    [Fact]
    public void CreateAccessToken_ExpiresAfterConfiguredLifetime()
    {
        var sut = CreateSut();

        var result = sut.CreateAccessToken(Guid.NewGuid(), "a@b.test", Guid.NewGuid(), TenantRole.Member);

        Assert.Equal(Now.UtcDateTime.AddMinutes(15), result.ExpiresAtUtc);
    }

    [Fact]
    public void CreateRefreshToken_ReturnsRawWithMatchingHashAndFutureExpiry()
    {
        var sut = CreateSut();

        var refresh = sut.CreateRefreshToken();

        Assert.False(string.IsNullOrWhiteSpace(refresh.RawToken));
        Assert.Equal(sut.Hash(refresh.RawToken), refresh.TokenHash);
        Assert.NotEqual(refresh.RawToken, refresh.TokenHash); // the hash is stored, not the raw value
        Assert.Equal(Now.UtcDateTime.AddDays(7), refresh.ExpiresAtUtc);
    }

    [Fact]
    public void Hash_IsDeterministicForSameInput()
    {
        var sut = CreateSut();

        Assert.Equal(sut.Hash("the-same-token"), sut.Hash("the-same-token"));
        Assert.NotEqual(sut.Hash("token-a"), sut.Hash("token-b"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("too-short-key")]
    public void Constructor_WithMissingOrShortKey_Throws(string key)
    {
        var options = Options.Create(new JwtSettings { SigningKey = key });

        Assert.Throws<InvalidOperationException>(
            () => new TokenService(options, new TestTimeProvider(Now)));
    }
}
