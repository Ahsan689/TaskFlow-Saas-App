namespace TaskFlow.Application.Features.Projects;

/// <summary>
/// Per-project task roll-up shown on the projects list: how many tasks a project has,
/// how many are Done, and how many are overdue (past due and not Done). Computed from
/// the current tenant's tasks only, since the task query is tenant-filtered.
/// </summary>
public sealed record ProjectTaskCounts(int Total, int Done, int Overdue)
{
    public static readonly ProjectTaskCounts Empty = new(0, 0, 0);
}
