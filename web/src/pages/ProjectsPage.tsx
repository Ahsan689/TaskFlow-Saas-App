import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAuth } from '../auth/AuthContext';
import { createProjectSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { useToast } from '../toast/ToastContext';
import type { ProjectDto } from '../types';

export function ProjectsPage() {
  const { logout } = useAuth();
  const queryClient = useQueryClient();
  const toast = useToast();

  const projectsQuery = useQuery({
    queryKey: ['projects'],
    queryFn: () => api.get<ProjectDto[]>('/api/projects'),
  });

  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});

  const createMutation = useMutation({
    mutationFn: (body: { name: string; description?: string }) =>
      api.post<ProjectDto>('/api/projects', body),
    onSuccess: (project) => {
      setName('');
      setDescription('');
      toast.success(`Project “${project.name}” created.`);
      queryClient.invalidateQueries({ queryKey: ['projects'] });
    },
    onError: (err) => {
      // A plan-limit breach comes back as a 400 DomainException from the API.
      const message =
        err instanceof ApiError
          ? (err.firstFieldError ?? err.problem?.detail ?? err.message)
          : 'Could not create the project. Please try again.';
      toast.error(message);
    },
  });

  function handleCreate(event: React.FormEvent) {
    event.preventDefault();

    const parsed = createProjectSchema.safeParse({
      name,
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
    createMutation.mutate(parsed.data);
  }

  return (
    <div className="page">
      <header className="page-header">
        <h1>Projects</h1>
        <div className="task-actions">
          <Link to="/members" className="back-link">
            Members
          </Link>
          <button type="button" className="secondary" onClick={logout}>
            Sign out
          </button>
        </div>
      </header>

      <section className="card">
        <h2>New project</h2>
        <form onSubmit={handleCreate} noValidate className="inline-form">
          <label>
            Name
            <input value={name} onChange={(e) => setName(e.target.value)} />
            {fieldErrors.name && <span className="field-error">{fieldErrors.name}</span>}
          </label>
          <label>
            Description <span className="optional">(optional)</span>
            <textarea value={description} onChange={(e) => setDescription(e.target.value)} rows={2} />
            {fieldErrors.description && (
              <span className="field-error">{fieldErrors.description}</span>
            )}
          </label>
          <button type="submit" disabled={createMutation.isPending}>
            {createMutation.isPending ? 'Creating…' : 'Create project'}
          </button>
        </form>
      </section>

      <section className="card">
        <h2>Your projects</h2>
        {projectsQuery.isLoading && <p>Loading…</p>}
        {projectsQuery.isError && <p className="form-error">Could not load projects.</p>}
        {projectsQuery.data && projectsQuery.data.length === 0 && (
          <p className="muted">No projects yet. Create your first one above.</p>
        )}
        {projectsQuery.data && projectsQuery.data.length > 0 && (
          <ul className="project-list">
            {projectsQuery.data.map((project) => {
              const percent =
                project.taskCount === 0
                  ? 0
                  : Math.round((project.doneCount / project.taskCount) * 100);
              return (
                <li key={project.id}>
                  <Link to={`/projects/${project.id}`} className="project-link">
                    <div className="project-main">
                      <span className="project-name">{project.name}</span>
                      {project.description && (
                        <span className="project-desc">{project.description}</span>
                      )}
                      <div className="project-progress">
                        <div
                          className="progress-track"
                          role="progressbar"
                          aria-valuenow={percent}
                          aria-valuemin={0}
                          aria-valuemax={100}
                          aria-label={`${project.name} progress`}
                        >
                          <div className="progress-fill" style={{ width: `${percent}%` }} />
                        </div>
                        <span className="progress-label">
                          {project.taskCount === 0
                            ? 'No tasks yet'
                            : `${project.doneCount}/${project.taskCount} done`}
                        </span>
                      </div>
                    </div>
                    <div className="project-side">
                      {project.overdueCount > 0 && (
                        <span className="badge badge-danger">{project.overdueCount} overdue</span>
                      )}
                      <span className="badge">{project.status}</span>
                    </div>
                  </Link>
                </li>
              );
            })}
          </ul>
        )}
      </section>
    </div>
  );
}
