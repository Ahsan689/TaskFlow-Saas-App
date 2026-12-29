import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { createProjectSchema } from '../auth/schemas';
import { api, ApiError } from '../lib/api';
import { useToast } from '../toast/ToastContext';
import type { ProjectDto } from '../types';

interface Props {
  project: ProjectDto;
}

/** Project title with inline rename/edit and delete (which also removes its tasks). */
export function ProjectHeader({ project }: Props) {
  const queryClient = useQueryClient();
  const navigate = useNavigate();
  const toast = useToast();

  const [editing, setEditing] = useState(false);
  const [name, setName] = useState(project.name);
  const [description, setDescription] = useState(project.description ?? '');
  const [error, setError] = useState<string | null>(null);

  const basePath = `/api/projects/${project.id}`;

  const updateProject = useMutation({
    mutationFn: (body: { name: string; description?: string }) => api.put<ProjectDto>(basePath, body),
    onSuccess: (updated) => {
      setEditing(false);
      setError(null);
      toast.success(`Project “${updated.name}” updated.`);
      queryClient.invalidateQueries({ queryKey: ['project', project.id] });
      queryClient.invalidateQueries({ queryKey: ['projects'] });
    },
    onError: (err) => {
      toast.error(
        err instanceof ApiError
          ? (err.firstFieldError ?? err.problem?.detail ?? err.message)
          : 'Could not save the project. Please try again.',
      );
    },
  });

  const deleteProject = useMutation({
    mutationFn: () => api.del<void>(basePath),
    onSuccess: () => {
      toast.success('Project deleted.');
      queryClient.invalidateQueries({ queryKey: ['projects'] });
      navigate('/projects', { replace: true });
    },
    onError: (err) => {
      const forbidden = err instanceof ApiError && err.status === 403;
      toast.error(
        forbidden
          ? 'You do not have permission to delete this project.'
          : 'Could not delete the project. Please try again.',
      );
    },
  });

  function startEdit() {
    setName(project.name);
    setDescription(project.description ?? '');
    setError(null);
    setEditing(true);
  }

  function handleSave(event: React.FormEvent) {
    event.preventDefault();
    const parsed = createProjectSchema.safeParse({
      name,
      description: description.trim() === '' ? undefined : description,
    });
    if (!parsed.success) {
      setError(parsed.error.issues[0]?.message ?? 'Invalid project');
      return;
    }
    updateProject.mutate(parsed.data);
  }

  function handleDelete() {
    if (window.confirm('Delete this project and all of its tasks? This cannot be undone.')) {
      deleteProject.mutate();
    }
  }

  if (editing) {
    return (
      <header className="page-header">
        <form onSubmit={handleSave} noValidate className="project-edit-form">
          <input aria-label="Project name" value={name} onChange={(e) => setName(e.target.value)} />
          <textarea
            aria-label="Project description"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
            rows={2}
          />
          {error && <span className="field-error">{error}</span>}
          <div className="task-actions">
            <button type="submit" disabled={updateProject.isPending}>
              {updateProject.isPending ? 'Saving…' : 'Save'}
            </button>
            <button type="button" className="secondary" onClick={() => setEditing(false)}>
              Cancel
            </button>
          </div>
        </form>
      </header>
    );
  }

  return (
    <header className="page-header">
      <div>
        <Link to="/projects" className="back-link">
          ← Projects
        </Link>
        <h1>{project.name}</h1>
      </div>
      <div className="task-actions">
        <button type="button" className="secondary" onClick={startEdit}>
          Edit
        </button>
        <button type="button" className="secondary" onClick={handleDelete} disabled={deleteProject.isPending}>
          {deleteProject.isPending ? 'Deleting…' : 'Delete'}
        </button>
      </div>
    </header>
  );
}
