import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { createTaskSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { TASK_STATUS_LABEL, TASK_STATUS_ORDER, TASK_STATUS_VALUE } from '../lib/taskStatus';
import type { ProjectDto, TaskDto, TaskStatusName } from '../types';

export function ProjectDetailPage() {
  const { projectId = '' } = useParams();
  const queryClient = useQueryClient();

  const projectQuery = useQuery({
    queryKey: ['project', projectId],
    queryFn: () => api.get<ProjectDto>(`/api/projects/${projectId}`),
    retry: false,
  });

  const tasksQuery = useQuery({
    queryKey: ['tasks', projectId],
    queryFn: () => api.get<TaskDto[]>(`/api/projects/${projectId}/tasks`),
    retry: false,
    // Only fetch tasks once we know the project is visible to this tenant.
    enabled: projectQuery.isSuccess,
  });

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);

  const createTask = useMutation({
    mutationFn: (body: { title: string; description?: string }) =>
      api.post<TaskDto>(`/api/projects/${projectId}/tasks`, body),
    onSuccess: () => {
      setTitle('');
      setDescription('');
      setFormError(null);
      queryClient.invalidateQueries({ queryKey: ['tasks', projectId] });
    },
    onError: (err) => {
      setFormError(
        err instanceof ApiError
          ? (err.firstFieldError ?? err.problem?.detail ?? err.message)
          : 'Could not create the task. Please try again.',
      );
    },
  });

  const updateStatus = useMutation({
    mutationFn: ({ taskId, status }: { taskId: string; status: TaskStatusName }) =>
      api.patch<TaskDto>(`/api/projects/${projectId}/tasks/${taskId}/status`, {
        status: TASK_STATUS_VALUE[status],
      }),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['tasks', projectId] });
    },
  });

  function handleCreate(event: React.FormEvent) {
    event.preventDefault();
    setFormError(null);

    const parsed = createTaskSchema.safeParse({
      title,
      description: description.trim() === '' ? undefined : description,
    });
    if (!parsed.success) {
      const errors: Record<string, string> = {};
      for (const issue of parsed.error.issues) {
        errors[issue.path.join('.')] = issue.message;
      }
      setFieldErrors(errors);
      return;
    }
    setFieldErrors({});
    createTask.mutate(parsed.data);
  }

  // A project that does not exist for this tenant comes back as 404.
  if (projectQuery.isError) {
    const notFound = projectQuery.error instanceof ApiError && projectQuery.error.status === 404;
    return (
      <div className="page">
        <p className="form-error">{notFound ? 'Project not found.' : 'Could not load the project.'}</p>
        <Link to="/projects">← Back to projects</Link>
      </div>
    );
  }

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <Link to="/projects" className="back-link">
            ← Projects
          </Link>
          <h1>{projectQuery.data?.name ?? 'Project'}</h1>
        </div>
      </header>

      <section className="card">
        <h2>New task</h2>
        <form onSubmit={handleCreate} noValidate className="inline-form">
          <label>
            Title
            <input value={title} onChange={(e) => setTitle(e.target.value)} />
            {fieldErrors.title && <span className="field-error">{fieldErrors.title}</span>}
          </label>
          <label>
            Description <span className="optional">(optional)</span>
            <textarea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} />
            {fieldErrors.description && (
              <span className="field-error">{fieldErrors.description}</span>
            )}
          </label>
          {formError && <p className="form-error">{formError}</p>}
          <button type="submit" disabled={createTask.isPending}>
            {createTask.isPending ? 'Adding…' : 'Add task'}
          </button>
        </form>
      </section>

      <section className="card">
        <h2>Tasks</h2>
        {tasksQuery.isLoading && <p>Loading…</p>}
        {tasksQuery.isError && <p className="form-error">Could not load tasks.</p>}
        {tasksQuery.data && tasksQuery.data.length === 0 && (
          <p className="muted">No tasks yet. Add your first one above.</p>
        )}
        {tasksQuery.data && tasksQuery.data.length > 0 && (
          <ul className="task-list">
            {tasksQuery.data.map((task) => (
              <li key={task.id} className={task.status === 'Done' ? 'task-done' : undefined}>
                <div className="task-main">
                  <span className="task-title">{task.title}</span>
                  {task.description && <span className="task-desc">{task.description}</span>}
                </div>
                <label className="status-select">
                  <span className="sr-only">Status</span>
                  <select
                    value={task.status}
                    disabled={updateStatus.isPending}
                    onChange={(e) =>
                      updateStatus.mutate({ taskId: task.id, status: e.target.value as TaskStatusName })
                    }
                  >
                    {TASK_STATUS_ORDER.map((status) => (
                      <option key={status} value={status}>
                        {TASK_STATUS_LABEL[status]}
                      </option>
                    ))}
                  </select>
                </label>
              </li>
            ))}
          </ul>
        )}
      </section>
    </div>
  );
}
