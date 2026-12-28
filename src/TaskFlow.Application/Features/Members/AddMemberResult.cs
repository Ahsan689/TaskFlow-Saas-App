namespace TaskFlow.Application.Features.Members;

/// <summary>Why adding a member failed, when it did.</summary>
public enum MemberError
{
    None = 0,

    /// <summary>The email already belongs to a user account.</summary>
    EmailInUse,

    /// <summary>Identity rejected the password (too weak / policy).</summary>
    WeakPassword
}

/// <summary>
/// The outcome of adding a member. On success it carries the new <see cref="MemberDto"/>;
/// on failure it carries a reason and any messages to surface. Identity failures
/// (duplicate email, weak password) are reported this way rather than thrown, so the
/// controller can map them to the right status code. Plan-limit and role violations
/// are not here — those throw a <c>DomainException</c> handled globally as 400.
/// </summary>
public sealed record AddMemberResult(
    MemberDto? Member,
    MemberError Error,
    IReadOnlyList<string> Messages)
{
    public bool Succeeded => Error == MemberError.None;

    public static AddMemberResult Success(MemberDto member) =>
        new(member, MemberError.None, Array.Empty<string>());

    public static AddMemberResult Fail(MemberError error, params string[] messages) =>
        new(null, error, messages);
}
