import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from '../auth/AuthContext';
import { createTaskSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { useToast } from '../toast/ToastContext';
import {
  UNASSIGNED,
  filterTasksByAssignee,
  filterTasksByDue,
  filterTasksByStatus,
  sortTasksByDue,
} from '../lib/taskFilter';
import { TASK_STATUS_LABEL, TASK_STATUS_ORDER } from '../lib/taskStatus';
import type { DueFilter, StatusFilter, TaskSort } from '../lib/taskFilter';
import { TaskRow } from '../components/TaskRow';
import { ProjectHeader } from '../components/ProjectHeader';
import type { MemberDto, ProjectDto, TaskDto } from '../types';

export function ProjectDetailPage() {
  const { projectId = '' } = useParams();
  const queryClient = useQueryClient();
  const { currentUser } = useAuth();
  const toast = useToast();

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

  // Members populate the assignee filter options (shared ['members'] cache).
  const membersQuery = useQuery({
    queryKey: ['members'],
    queryFn: () => api.get<MemberDto[]>('/api/members'),
    enabled: projectQuery.isSuccess,
  });
  const members = membersQuery.data ?? [];

  const [assigneeFilter, setAssigneeFilter] = useState('');
  const [statusFilter, setStatusFilter] = useState<StatusFilter>('');
  const [dueFilter, setDueFilter] = useState<DueFilter>('');
  const [sort, setSort] = useState<TaskSort>('');

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [dueDate, setDueDate] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  const createTask = useMutation({
    mutationFn: (body: { title: string; description?: string; dueDate?: string }) =>
      api.post<TaskDto>(`/api/projects/${projectId}/tasks`, body),
    onSuccess: () => {
      setTitle('');
      setDescription('');
      setDueDate('');
      queryClient.invalidateQueries({ queryKey: ['tasks', projectId] });
    },
    onError: (err) => {
      toast.error(
        err instanceof ApiError
          ? (err.firstFieldError ?? err.problem?.detail ?? err.message)
          : 'Could not create the task. Please try again.',
      );
    },
  });

  function handleCreate(event: React.FormEvent) {
    event.preventDefault();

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
    createTask.mutate({
      ...parsed.data,
      dueDate: dueDate === '' ? undefined : dueDate,
    });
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
      {projectQuery.data ? (
        <ProjectHeader project={projectQuery.data} />
      ) : (
        <header className="page-header">
          <div>
            <Link to="/projects" className="back-link">
              ← Projects
            </Link>
            <h1>Project</h1>
          </div>
        </header>
      )}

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
          <label>
            Due date <span className="optional">(optional)</span>
            <input type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
          </label>
          <button type="submit" disabled={createTask.isPending}>
            {createTask.isPending ? 'Adding…' : 'Add task'}
          </button>
        </form>
      </section>

      <section className="card">
        <div className="card-header">
          <h2>Tasks</h2>
          {tasksQuery.data && tasksQuery.data.length > 0 && (
            <div className="task-filters">
              <label className="status-select">
                <span className="sr-only">Filter by status</span>
                <select
                  value={statusFilter}
                  onChange={(e) => setStatusFilter(e.target.value as StatusFilter)}
                >
                  <option value="">All statuses</option>
                  {TASK_STATUS_ORDER.map((status) => (
                    <option key={status} value={status}>
                      {TASK_STATUS_LABEL[status]}
                    </option>
                  ))}
                </select>
              </label>
              <label className="status-select">
                <span className="sr-only">Filter by due date</span>
                <select value={dueFilter} onChange={(e) => setDueFilter(e.target.value as DueFilter)}>
                  <option value="">Any due date</option>
                  <option value="overdue">Overdue</option>
                  <option value="week">Due this week</option>
                  <option value="none">No due date</option>
                </select>
              </label>
              <label className="status-select">
                <span className="sr-only">Sort tasks</span>
                <select value={sort} onChange={(e) => setSort(e.target.value as TaskSort)}>
                  <option value="">Newest first</option>
                  <option value="dueAsc">Due soonest</option>
                  <option value="dueDesc">Due latest</option>
                </select>
              </label>
              <label className="status-select">
                <span className="sr-only">Filter by assignee</span>
                <select
                  value={assigneeFilter}
                  onChange={(e) => setAssigneeFilter(e.target.value)}
                >
                  <option value="">All assignees</option>
                  {currentUser && <option value={currentUser.userId}>Assigned to me</option>}
                  <option value={UNASSIGNED}>Unassigned</option>
                  {members
                    // The current user is already covered by "Assigned to me".
                    .filter((m) => m.userId !== currentUser?.userId)
                    .map((member) => (
                      <option key={member.userId} value={member.userId}>
                        {member.displayName ?? member.email}
                      </option>
                    ))}
                </select>
              </label>
            </div>
          )}
        </div>
        {tasksQuery.isLoading && <p>Loading…</p>}
        {tasksQuery.isError && <p className="form-error">Could not load tasks.</p>}
        {tasksQuery.data && tasksQuery.data.length === 0 && (
          <p className="muted">No tasks yet. Add your first one above.</p>
        )}
        {tasksQuery.data && tasksQuery.data.length > 0 && (() => {
          const visibleTasks = sortTasksByDue(
            filterTasksByDue(
              filterTasksByStatus(
                filterTasksByAssignee(tasksQuery.data, assigneeFilter),
                statusFilter,
              ),
              dueFilter,
            ),
            sort,
          );
          if (visibleTasks.length === 0) {
            return <p className="muted">No tasks match this filter.</p>;
          }
          return (
            <ul className="task-list">
              {visibleTasks.map((task) => (
                <TaskRow key={task.id} task={task} projectId={projectId} />
              ))}
            </ul>
          );
        })()}
      </section>
    </div>
  );
}
