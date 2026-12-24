using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using TaskFlow.Api.Middleware;
using TaskFlow.Domain.Exceptions;
using Xunit;

namespace TaskFlow.Tests.Integration.Api;

/// <summary>
/// Unit-style tests for the exception-to-ProblemDetails mapping. No server or
/// database is needed: the handler is driven directly with a fake HTTP context.
/// </summary>
public sealed class DomainExceptionHandlerTests
{
    private readonly DomainExceptionHandler _handler =
        new(NullLogger<DomainExceptionHandler>.Instance);

    [Fact]
    public async Task TryHandleAsync_WithDomainException_Writes400ProblemDetails()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var handled = await _handler.TryHandleAsync(
            context,
            new DomainException("Project name is required."),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal("application/problem+json", context.Response.ContentType);

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(400, document.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(
            "Project name is required.",
            document.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task TryHandleAsync_WithNonDomainException_ReturnsFalseAndLeavesResponseUntouched()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var handled = await _handler.TryHandleAsync(
            context,
            new InvalidOperationException("internal"),
            CancellationToken.None);

        Assert.False(handled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode); // default, untouched
    }
}
