using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Exceptions;

namespace TaskFlow.Application.Features.Tasks;

/// <inheritdoc cref="ITaskService"/>
public sealed class TaskService : ITaskService
{
    private readonly IAppDbContext _db;

    public TaskService(IAppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<TaskDto>?> ListAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        // Confirm the project is visible to the current tenant before listing its
        // tasks. If it is not, return null so the API responds 404 instead of an
        // empty list, which would otherwise be indistinguishable from "no tasks".
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        var tasks = await _db.Tasks
            .Where(t => t.ProjectId == projectId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ThenBy(t => t.Id)
            .ToListAsync(cancellationToken);

        return tasks.Select(TaskDto.FromEntity).ToList();
    }

    public async Task<TaskDto?> CreateAsync(
        Guid projectId,
        CreateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        // The task must belong to a project the current tenant owns. The project
        // lookup runs through the global query filter, so a project from another
        // tenant simply is not found.
        if (!await ProjectExistsAsync(projectId, cancellationToken))
        {
            return null;
        }

        // The entity validates its own title; TenantId is stamped by the save
        // interceptor from the token, so we never set it here.
        var task = new TaskItem(projectId, request.Title, request.Description, request.DueDate);
        _db.Tasks.Add(task);
        await _db.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<TaskDto?> UpdateStatusAsync(
        Guid projectId,
        Guid taskId,
        TaskItemStatus status,
        CancellationToken cancellationToken = default)
    {
        // Query-filtered to the current tenant: a task owned by another tenant (or
        // under a different project) is not found, and the API returns 404.
        var task = await _db.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return null;
        }

        task.MoveTo(status);
        await _db.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<TaskDto?> UpdateAsync(
        Guid projectId,
        Guid taskId,
        UpdateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return null;
        }

        // The entity validates its own title; a blank title throws DomainException.
        task.Rename(request.Title);
        task.UpdateDescription(request.Description);
        await _db.SaveChangesAsync(cancellationToken);

        return TaskDto.FromEntity(task);
    }

    public async Task<TaskDto?> UpdateAssigneeAsync(
        Guid projectId,
        Guid taskId,
        Guid? assigneeUserId,
        CancellationToken cancellationToken = default)
    {
        // Query-filtered to the current tenant: a task owned by another tenant (or
        // under a different project) is not found, and the API returns 404.
        var task = await _db.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return null;
        }

        if (assigneeUserId is null)
        {
            task.Unassign();
        }
        else
        {
            // The assignee must belong to the current tenant. The membership lookup
            // runs through the global query filter, so a user from another tenant is
            // not found — which both validates the input and keeps the assignment
            // tenant-isolated. A 400 (not 404) because the task itself does exist.
            var isMember = await _db.Memberships
                .AnyAsync(m => m.UserId == assigneeUserId.Value, cancellationToken);
            if (!isMember)
            {
                throw new DomainException("The assignee must be a member of this organization.");
            }

            task.AssignTo(assigneeUserId.Value);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return TaskDto.FromEntity(task);
    }

    public async Task<TaskDto?> UpdateDueDateAsync(
        Guid projectId,
        Guid taskId,
        DateOnly? dueDate,
        CancellationToken cancellationToken = default)
    {
        // Query-filtered to the current tenant: a task owned by another tenant (or
        // under a different project) is not found, and the API returns 404.
        var task = await _db.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return null;
        }

        task.SetDueDate(dueDate);
        await _db.SaveChangesAsync(cancellationToken);
        return TaskDto.FromEntity(task);
    }

    public async Task<bool> DeleteAsync(
        Guid projectId,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        var task = await _db.Tasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.ProjectId == projectId, cancellationToken);

        if (task is null)
        {
            return false;
        }

        _db.Tasks.Remove(task);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Task<bool> ProjectExistsAsync(Guid projectId, CancellationToken cancellationToken)
        => _db.Projects.AnyAsync(p => p.Id == projectId, cancellationToken);
}
