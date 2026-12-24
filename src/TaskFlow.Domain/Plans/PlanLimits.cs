using TaskFlow.Domain.Enums;

namespace TaskFlow.Domain.Plans;

/// <summary>
/// The hard limits each subscription plan imposes. This is domain knowledge —
/// "what a Free tenant may have" — kept in one place so the numbers are not
/// scattered across services or the UI. The Application layer reads these to
/// enforce limits before creating resources; the UI may read them too, but the
/// UI is never the only place a limit is enforced (see CLAUDE.md).
/// </summary>
public static class PlanLimits
{
    /// <summary>Represents "no limit" for paid plans.</summary>
    public const int Unlimited = int.MaxValue;

    /// <summary>The most projects a tenant on the given plan may have.</summary>
    public static int MaxProjects(PlanType plan) => plan switch
    {
        PlanType.Free => 3,
        PlanType.Pro => Unlimited,
        _ => 0
    };

    /// <summary>The most users (memberships) a tenant on the given plan may have.</summary>
    public static int MaxUsers(PlanType plan) => plan switch
    {
        PlanType.Free => 5,
        PlanType.Pro => Unlimited,
        _ => 0
    };
}
