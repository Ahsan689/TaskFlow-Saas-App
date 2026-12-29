import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ProjectDetailPage } from './ProjectDetailPage';
import { api } from '../lib/api';
import { useAuth } from '../auth/AuthContext';
import { ToastProvider } from '../toast/ToastContext';
import type { MemberDto, ProjectDto, TaskDto } from '../types';

vi.mock('../lib/api', () => ({
  api: {
    get: vi.fn(),
    post: vi.fn().mockResolvedValue({}),
    patch: vi.fn().mockResolvedValue({}),
    put: vi.fn().mockResolvedValue({}),
    del: vi.fn().mockResolvedValue(undefined),
  },
  ApiError: class ApiError extends Error {
    status = 0;
  },
}));

vi.mock('../auth/AuthContext', () => ({ useAuth: vi.fn() }));

const project: ProjectDto = {
  id: 'p1',
  name: 'Website',
  description: null,
  status: 'Active',
  taskCount: 0,
  doneCount: 0,
  overdueCount: 0,
  createdAtUtc: '',
  updatedAtUtc: '',
};

const members: MemberDto[] = [
  { userId: 'u1', email: 'me@x.test', displayName: 'Me', role: 'Member' },
  { userId: 'u2', email: 'other@x.test', displayName: 'Other', role: 'Member' },
];

function task(partial: Partial<TaskDto> & Pick<TaskDto, 'id' | 'title'>): TaskDto {
  return {
    projectId: 'p1',
    description: null,
    status: 'Todo',
    assigneeUserId: null,
    dueDate: null,
    createdAtUtc: '',
    updatedAtUtc: '',
    ...partial,
  };
}

// Alpha: mine, Todo, no due date. Beta: other, Done, long past (done ⇒ not overdue).
// Gamma: unassigned, InProgress, long past (⇒ overdue).
const tasks: TaskDto[] = [
  task({ id: 't1', title: 'Alpha', assigneeUserId: 'u1', status: 'Todo' }),
  task({ id: 't2', title: 'Beta', assigneeUserId: 'u2', status: 'Done', dueDate: '2020-01-01' }),
  task({ id: 't3', title: 'Gamma', status: 'InProgress', dueDate: '2020-02-01' }),
];

function mockGet(taskList: TaskDto[] = tasks) {
  vi.mocked(api.get).mockImplementation((url: string) => {
    if (url === '/api/projects/p1') return Promise.resolve(project) as never;
    if (url === '/api/projects/p1/tasks') return Promise.resolve(taskList) as never;
    if (url === '/api/members') return Promise.resolve(members) as never;
    return Promise.reject(new Error(`unexpected GET ${url}`)) as never;
  });
}

function renderPage() {
  vi.mocked(useAuth).mockReturnValue({
    currentUser: { userId: 'u1', role: 'Member' },
    logout: vi.fn(),
    isAuthenticated: true,
    login: vi.fn(),
    register: vi.fn(),
  });

  const client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter initialEntries={['/projects/p1']}>
          <Routes>
            <Route path="/projects/:projectId" element={<ProjectDetailPage />} />
          </Routes>
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  );
}

afterEach(() => vi.clearAllMocks());

describe('ProjectDetailPage', () => {
  it('lists all of the project tasks', async () => {
    mockGet();
    renderPage();

    expect(await screen.findByText('Alpha')).toBeTruthy();
    expect(screen.getByText('Beta')).toBeTruthy();
    expect(screen.getByText('Gamma')).toBeTruthy();
  });

  it('filters by status', async () => {
    mockGet();
    const user = userEvent.setup();
    renderPage();
    await screen.findByText('Alpha');

    await user.selectOptions(screen.getByLabelText('Filter by status'), 'Done');

    expect(screen.getByText('Beta')).toBeTruthy();
    expect(screen.queryByText('Alpha')).toBeNull();
    expect(screen.queryByText('Gamma')).toBeNull();
  });

  it('filters by due date (overdue excludes done tasks)', async () => {
    mockGet();
    const user = userEvent.setup();
    renderPage();
    await screen.findByText('Alpha');

    await user.selectOptions(screen.getByLabelText('Filter by due date'), 'overdue');

    // Gamma is past due and unfinished; Beta is past due but Done, so not overdue.
    expect(screen.getByText('Gamma')).toBeTruthy();
    expect(screen.queryByText('Beta')).toBeNull();
    expect(screen.queryByText('Alpha')).toBeNull();
  });

  it('sorts by due date (soonest first, undated last)', async () => {
    mockGet();
    const user = userEvent.setup();
    const { container } = renderPage();
    await screen.findByText('Alpha');

    await user.selectOptions(screen.getByLabelText('Sort tasks'), 'dueAsc');

    // Beta 2020-01-01, Gamma 2020-02-01, then Alpha (no due date) last.
    const titles = Array.from(container.querySelectorAll('.task-title')).map(
      (el) => el.firstChild?.textContent,
    );
    expect(titles).toEqual(['Beta', 'Gamma', 'Alpha']);
  });

  it('shows the empty message when filters match nothing', async () => {
    mockGet();
    const user = userEvent.setup();
    renderPage();
    await screen.findByText('Alpha');

    // Mine + Done: Alpha is mine but Todo; nothing matches both.
    await user.selectOptions(screen.getByLabelText('Filter by assignee'), 'u1');
    await user.selectOptions(screen.getByLabelText('Filter by status'), 'Done');

    expect(screen.getByText('No tasks match this filter.')).toBeTruthy();
  });

  it('shows a toast when creating a task fails', async () => {
    mockGet();
    vi.mocked(api.post).mockRejectedValueOnce(new Error('boom'));
    const user = userEvent.setup();
    renderPage();
    await screen.findByText('Alpha');

    await user.type(screen.getByLabelText('Title'), 'New task');
    await user.click(screen.getByRole('button', { name: /add task/i }));

    expect(await screen.findByText('Could not create the task. Please try again.')).toBeTruthy();
  });
});
