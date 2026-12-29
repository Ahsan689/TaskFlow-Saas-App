import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ProjectsPage } from './ProjectsPage';
import { api } from '../lib/api';
import { useAuth } from '../auth/AuthContext';
import { ToastProvider } from '../toast/ToastContext';
import type { ProjectDto } from '../types';

vi.mock('../lib/api', () => ({
  api: {
    get: vi.fn(),
    post: vi.fn().mockResolvedValue({}),
  },
  ApiError: class ApiError extends Error {
    status = 0;
  },
}));

vi.mock('../auth/AuthContext', () => ({ useAuth: vi.fn() }));

function project(partial: Partial<ProjectDto> & Pick<ProjectDto, 'id' | 'name'>): ProjectDto {
  return {
    description: null,
    status: 'Active',
    taskCount: 0,
    doneCount: 0,
    overdueCount: 0,
    createdAtUtc: '',
    updatedAtUtc: '',
    ...partial,
  };
}

const projects: ProjectDto[] = [
  project({ id: 'p1', name: 'Alpha', taskCount: 4, doneCount: 1, overdueCount: 2 }),
  project({ id: 'p2', name: 'Beta' }),
];

function renderPage() {
  vi.mocked(useAuth).mockReturnValue({
    currentUser: { userId: 'u1', role: 'Owner' },
    logout: vi.fn(),
    isAuthenticated: true,
    login: vi.fn(),
    register: vi.fn(),
  });
  vi.mocked(api.get).mockResolvedValue(projects);

  const client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter>
          <ProjectsPage />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  );
}

afterEach(() => vi.clearAllMocks());

describe('ProjectsPage', () => {
  it('shows done/total progress for a project with tasks', async () => {
    renderPage();
    expect(await screen.findByText('1/4 done')).toBeTruthy();

    const bar = screen.getByRole('progressbar', { name: 'Alpha progress' });
    expect(bar.getAttribute('aria-valuenow')).toBe('25');
  });

  it('shows "No tasks yet" for an empty project', async () => {
    renderPage();
    expect(await screen.findByText('No tasks yet')).toBeTruthy();
  });

  it('shows an overdue badge only when there are overdue tasks', async () => {
    renderPage();
    await screen.findByText('1/4 done');

    // Alpha has 2 overdue; Beta has none.
    expect(screen.getByText('2 overdue')).toBeTruthy();
    expect(screen.queryByText('0 overdue')).toBeNull();
  });
});
