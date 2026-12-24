using System.Net;
using System.Net.Http.Json;
using TaskFlow.Application.Features.Auth;
using TaskFlow.Tests.Integration.Fixtures;
using Xunit;

namespace TaskFlow.Tests.Integration.Api;

/// <summary>
/// Exercises the auth endpoints through the real HTTP pipeline against SQL Server:
/// routing, model binding, validation, JWT issuing, and — for register — the
/// multi-entity sign-up transaction on the actual database engine.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class AuthEndpointsTests : IAsyncLifetime
{
    private readonly TaskFlowApiFactory _factory;
    private readonly HttpClient _client;

    public AuthEndpointsTests(SqlServerFixture fixture)
    {
        _factory = new TaskFlowApiFactory(fixture.ConnectionString);
        _client = _factory.CreateClient();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@test.local";

    private Task<HttpResponseMessage> RegisterAsync(string email, string password = "Str0ngPass1") =>
        _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(email, password, "Acme Inc", "Owner"));

    [Fact]
    public async Task Register_WithValidInput_Returns200WithTokens()
    {
        var response = await RegisterAsync(UniqueEmail());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = await response.Content.ReadFromJsonAsync<AuthResult>();
        Assert.NotNull(tokens);
        Assert.False(string.IsNullOrWhiteSpace(tokens!.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(tokens.RefreshToken));
    }

    [Fact]
    public async Task Register_WithInvalidInput_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("not-an-email", "short", "", null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_Returns409()
    {
        var email = UniqueEmail();
        var first = await RegisterAsync(email);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await RegisterAsync(email);

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Login_WithValidCredentials_Returns200WithTokens()
    {
        var email = UniqueEmail();
        await RegisterAsync(email, "Str0ngPass1");

        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(email, "Str0ngPass1"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = await response.Content.ReadFromJsonAsync<AuthResult>();
        Assert.False(string.IsNullOrWhiteSpace(tokens!.AccessToken));
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var email = UniqueEmail();
        await RegisterAsync(email, "Str0ngPass1");

        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(email, "WrongPass1"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndOldTokenIsRejected()
    {
        var registered = await RegisterAsync(UniqueEmail());
        var tokens = await registered.Content.ReadFromJsonAsync<AuthResult>();

        var refreshed = await _client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshRequest(tokens!.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);

        // Reusing the now-rotated token fails.
        var reuse = await _client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshRequest(tokens.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }
}
