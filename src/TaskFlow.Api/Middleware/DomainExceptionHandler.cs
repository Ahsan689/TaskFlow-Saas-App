using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.Domain.Exceptions;

namespace TaskFlow.Api.Middleware;

/// <summary>
/// Translates a <see cref="DomainException"/> (a broken business rule) into a
/// clean RFC 7807 <c>400 Bad Request</c> response. Returns <c>false</c> for any
/// other exception so the next handler in the chain
/// (<see cref="GlobalExceptionHandler"/>) can deal with it.
///
/// <para>
/// Only the domain message is surfaced — never a stack trace or internal detail.
/// </para>
/// </summary>
public sealed class DomainExceptionHandler : IExceptionHandler
{
    private readonly ILogger<DomainExceptionHandler> _logger;

    public DomainExceptionHandler(ILogger<DomainExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainException)
        {
            return false;
        }

        // A broken business rule is expected and caller-fixable: log at Warning,
        // not Error, and never include tokens or internals.
        _logger.LogWarning(domainException, "Domain rule violated: {Message}", domainException.Message);

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Invalid request",
            Detail = domainException.Message,
            Type = "https://datatracker.ietf.org/doc/html/rfc7231#section-6.5.1",
        };

        httpContext.Response.StatusCode = problem.Status.Value;
        // Pass the content type explicitly: WriteAsJsonAsync would otherwise force
        // "application/json" and overwrite a manually set header.
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: (JsonSerializerOptions?)null,
            contentType: "application/problem+json",
            cancellationToken);

        return true;
    }
}
