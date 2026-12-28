import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createTaskSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { TASK_STATUS_LABEL, TASK_STATUS_ORDER, TASK_STATUS_VALUE } from '../lib/taskStatus';
import type { TaskDto, TaskStatusName } from '../types';

interface Props {
  task: TaskDto;
  projectId: string;
}

/** One task in the list: status dropdown, inline edit, and delete. */
export function TaskRow({ task, projectId }: Props) {
  const queryClient = useQueryClient();
  const invalidate = () => queryClient.invalidateQueries({ queryKey: ['tasks', projectId] });

  const [editing, setEditing] = useState(false);
  const [editTitle, setEditTitle] = useState(task.title);
  const [editDescription, setEditDescription] = useState(task.description ?? '');
  const [editError, setEditError] = useState<string | null>(null);

  const basePath = `/api/projects/${projectId}/tasks/${task.id}`;

  const updateStatus = useMutation({
    mutationFn: (status: TaskStatusName) =>
      api.patch<TaskDto>(`${basePath}/status`, { status: TASK_STATUS_VALUE[status] }),
    onSuccess: invalidate,
  });

  const updateTask = useMutation({
    mutationFn: (body: { title: string; description?: string }) => api.put<TaskDto>(basePath, body),
    onSuccess: () => {
      setEditing(false);
      setEditError(null);
      invalidate();
    },
    onError: (err) => {
      setEditError(
        err instanceof ApiError
          ? (err.firstFieldError ?? err.problem?.detail ?? err.message)
          : 'Could not save the task. Please try again.',
      );
    },
  });

  const deleteTask = useMutation({
    mutationFn: () => api.del<void>(basePath),
    onSuccess: invalidate,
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

  return (
    <li className={task.status === 'Done' ? 'task-done' : undefined}>
      <div className="task-main">
        <span className="task-title">{task.title}</span>
        {task.description && <span className="task-desc">{task.description}</span>}
      </div>
      <div className="task-actions">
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
