namespace TaskFlow.Domain.Exceptions;

/// <summary>
/// Thrown when a domain invariant is violated — for example, trying to create a
/// project with a blank name. These represent broken business rules, not bugs.
///
/// The API's global exception middleware catches these and maps them to an
/// RFC 7807 <c>ProblemDetails</c> response (typically HTTP 400/409), so the rest
/// of the code can enforce rules by throwing rather than threading result codes
/// through every call.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message)
        : base(message)
    {
    }
}
