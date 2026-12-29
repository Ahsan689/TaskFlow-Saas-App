import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { createTaskSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { TASK_STATUS_LABEL, TASK_STATUS_ORDER, TASK_STATUS_VALUE } from '../lib/taskStatus';
import { isOverdue } from '../lib/dueDate';
import { useToast } from '../toast/ToastContext';
import type { MemberDto, TaskDto, TaskStatusName } from '../types';

interface Props {
  task: TaskDto;
  projectId: string;
}

/** One task in the list: status dropdown, inline edit, and delete. */
export function TaskRow({ task, projectId }: Props) {
  const queryClient = useQueryClient();
  const toast = useToast();
  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['tasks', projectId] });

  const [editing, setEditing] = useState(false);
  const [editTitle, setEditTitle] = useState(task.title);
  const [editDescription, setEditDescription] = useState(task.description ?? '');
  const [editError, setEditError] = useState<string | null>(null);

  const basePath = `/api/projects/${projectId}/tasks/${task.id}`;

  // Tenant members populate the assignee dropdown. React Query dedupes this key, so
  // all task rows share one fetch (and the members page's cache).
  const membersQuery = useQuery({
    queryKey: ['members'],
    queryFn: () => api.get<MemberDto[]>('/api/members'),
  });
  const members = membersQuery.data ?? [];

  const updateStatus = useMutation({
    mutationFn: (status: TaskStatusName) =>
      api.patch<TaskDto>(`${basePath}/status`, { status: TASK_STATUS_VALUE[status] }),
    onSuccess: invalidate,
    onError: () => toast.error('Could not update the status. Please try again.'),
  });

  const updateAssignee = useMutation({
    mutationFn: (assigneeUserId: string | null) =>
      api.patch<TaskDto>(`${basePath}/assignee`, { assigneeUserId }),
    onSuccess: invalidate,
    onError: (err) =>
      toast.error(
        err instanceof ApiError
          ? (err.problem?.detail ?? err.message)
          : 'Could not update the assignee. Please try again.',
      ),
  });

  const updateTask = useMutation({
    mutationFn: (body: { title: string; description?: string }) => api.put<TaskDto>(basePath, body),
    onSuccess: () => {
      setEditing(false);
      setEditError(null);
      toast.success('Task updated.');
      invalidate();
    },
    onError: (err) => {
      toast.error(
        err instanceof ApiError
          ? (err.firstFieldError ?? err.problem?.detail ?? err.message)
          : 'Could not save the task. Please try again.',
      );
    },
  });

  const updateDueDate = useMutation({
    mutationFn: (dueDate: string | null) =>
      api.patch<TaskDto>(`${basePath}/due-date`, { dueDate }),
    onSuccess: invalidate,
    onError: () => toast.error('Could not update the due date. Please try again.'),
  });

  const deleteTask = useMutation({
    mutationFn: () => api.del<void>(basePath),
    onSuccess: () => {
      toast.success('Task deleted.');
      invalidate();
    },
    onError: () => toast.error('Could not delete the task. Please try again.'),
  });

  function startEdit() {
    setEditTitle(task.title);
    setEditDescription(task.description ?? '');
    setEditError(null);
    setEditing(true);
  }

  function handleSave(event: React.FormEvent) {
    event.preventDefault();
    const parsed = createTaskSchema.safeParse({
      title: editTitle,
      description: editDescription.trim() === '' ? undefined : editDescription,
    });
    if (!parsed.success) {
      setEditError(parsed.error.issues[0]?.message ?? 'Invalid task');
      return;
    }
    updateTask.mutate(parsed.data);
  }

  function handleDelete() {
    if (window.confirm(`Delete “${task.title}”?`)) {
      deleteTask.mutate();
    }
  }

  if (editing) {
    return (
      <li>
        <form onSubmit={handleSave} noValidate className="task-edit-form">
          <input
            aria-label="Task title"
            value={editTitle}
            onChange={(e) => setEditTitle(e.target.value)}
          />
          <textarea
            aria-label="Task description"
            value={editDescription}
            onChange={(e) => setEditDescription(e.target.value)}
            rows={2}
          />
          {editError && <span className="field-error">{editError}</span>}
          <div className="task-actions">
            <button type="submit" disabled={updateTask.isPending}>
              {updateTask.isPending ? 'Saving…' : 'Save'}
            </button>
            <button type="button" className="secondary" onClick={() => setEditing(false)}>
              Cancel
            </button>
          </div>
        </form>
      </li>
    );
  }

  const overdue = isOverdue(task);

  return (
    <li className={task.status === 'Done' ? 'task-done' : undefined}>
      <div className="task-main">
        <span className="task-title">
          {task.title}
          {overdue && <span className="task-overdue">Overdue</span>}
        </span>
        {task.description && <span className="task-desc">{task.description}</span>}
      </div>
      <div className="task-actions">
        <label className="status-select">
          <span className="sr-only">Due date</span>
          <input
            type="date"
            aria-label="Due date"
            className={overdue ? 'due-input is-overdue' : 'due-input'}
            value={task.dueDate ?? ''}
            disabled={updateDueDate.isPending}
            onChange={(e) => updateDueDate.mutate(e.target.value === '' ? null : e.target.value)}
          />
        </label>
        <label className="status-select">
          <span className="sr-only">Assignee</span>
          <select
            value={task.assigneeUserId ?? ''}
            disabled={updateAssignee.isPending}
            onChange={(e) => updateAssignee.mutate(e.target.value === '' ? null : e.target.value)}
          >
            <option value="">Unassigned</option>
            {members.map((member) => (
              <option key={member.userId} value={member.userId}>
                {member.displayName ?? member.email}
              </option>
            ))}
            {/* A member removed after assignment is no longer in the list; keep the
                current value selectable so the dropdown still shows it. */}
            {task.assigneeUserId && !members.some((m) => m.userId === task.assigneeUserId) && (
              <option value={task.assigneeUserId}>Former member</option>
            )}
          </select>
        </label>
        <label className="status-select">
          <span className="sr-only">Status</span>
          <select
            value={task.status}
            disabled={updateStatus.isPending}
            onChange={(e) => updateStatus.mutate(e.target.value as TaskStatusName)}
          >
            {TASK_STATUS_ORDER.map((status) => (
              <option key={status} value={status}>
                {TASK_STATUS_LABEL[status]}
              </option>
            ))}
          </select>
        </label>
        <button type="button" className="secondary" onClick={startEdit}>
          Edit
        </button>
        <button type="button" className="secondary" onClick={handleDelete} disabled={deleteTask.isPending}>
          {deleteTask.isPending ? 'Deleting…' : 'Delete'}
        </button>
      </div>
    </li>
  );
}
