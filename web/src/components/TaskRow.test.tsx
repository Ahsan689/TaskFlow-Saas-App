import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { TaskRow } from './TaskRow';
import { api } from '../lib/api';
import { ToastProvider } from '../toast/ToastContext';
import type { TaskDto } from '../types';

// Mock the API client so no real requests are made; the mutations call these.
vi.mock('../lib/api', () => ({
  api: {
    get: vi.fn().mockResolvedValue([]),
    patch: vi.fn().mockResolvedValue({}),
    put: vi.fn().mockResolvedValue({}),
    del: vi.fn().mockResolvedValue(undefined),
  },
  ApiError: class ApiError extends Error {},
}));

const task: TaskDto = {
  id: 't1',
  projectId: 'p1',
  title: 'My task',
  description: null,
  status: 'Todo',
  assigneeUserId: null,
  dueDate: null,
  createdAtUtc: '',
  updatedAtUtc: '',
};

function renderRow(taskOverride: TaskDto = task) {
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <ul>
          <TaskRow task={taskOverride} projectId="p1" />
        </ul>
      </ToastProvider>
    </QueryClientProvider>,
  );
}

const members = [
  { userId: 'u1', email: 'aisha@x.test', displayName: 'Aisha', role: 'Member' },
  { userId: 'u2', email: 'bilal@x.test', displayName: 'Bilal', role: 'Viewer' },
];

afterEach(() => vi.clearAllMocks());

describe('TaskRow', () => {
  it('deletes the task after the user confirms', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const user = userEvent.setup();
    renderRow();

    await user.click(screen.getByRole('button', { name: /delete/i }));

    await waitFor(() => expect(api.del).toHaveBeenCalledWith('/api/projects/p1/tasks/t1'));
  });

  it('does not delete when the user cancels the confirm', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const user = userEvent.setup();
    renderRow();

    await user.click(screen.getByRole('button', { name: /delete/i }));

    expect(api.del).not.toHaveBeenCalled();
  });

  it('assigns the task to a member via PATCH', async () => {
    vi.mocked(api.get).mockResolvedValue(members);
    const user = userEvent.setup();
    renderRow();

    // Wait for the members query to populate the dropdown.
    await screen.findByRole('option', { name: 'Aisha' });
    await user.selectOptions(screen.getByLabelText('Assignee'), 'u1');

    await waitFor(() =>
      expect(api.patch).toHaveBeenCalledWith('/api/projects/p1/tasks/t1/assignee', {
        assigneeUserId: 'u1',
      }),
    );
  });

  it('unassigns the task (null) via PATCH', async () => {
    vi.mocked(api.get).mockResolvedValue(members);
    const user = userEvent.setup();
    renderRow({ ...task, assigneeUserId: 'u1' });

    await screen.findByRole('option', { name: 'Aisha' });
    await user.selectOptions(screen.getByLabelText('Assignee'), 'Unassigned');

    await waitFor(() =>
      expect(api.patch).toHaveBeenCalledWith('/api/projects/p1/tasks/t1/assignee', {
        assigneeUserId: null,
      }),
    );
  });

  it('sets a due date via PATCH', async () => {
    renderRow();

    fireEvent.change(screen.getByLabelText('Due date'), { target: { value: '2027-03-15' } });

    await waitFor(() =>
      expect(api.patch).toHaveBeenCalledWith('/api/projects/p1/tasks/t1/due-date', {
        dueDate: '2027-03-15',
      }),
    );
  });

  it('shows an overdue badge for a past due date on an unfinished task', () => {
    renderRow({ ...task, dueDate: '2020-01-01', status: 'Todo' });

    expect(screen.getByText('Overdue')).toBeTruthy();
  });

  it('does not show an overdue badge for a done task', () => {
    renderRow({ ...task, dueDate: '2020-01-01', status: 'Done' });

    expect(screen.queryByText('Overdue')).toBeNull();
  });

  it('saves an edit via PUT', async () => {
    const user = userEvent.setup();
    renderRow();

    await user.click(screen.getByRole('button', { name: /edit/i }));
    const titleInput = screen.getByLabelText('Task title');
    await user.clear(titleInput);
    await user.type(titleInput, 'Renamed');
    await user.click(screen.getByRole('button', { name: /save/i }));

    await waitFor(() =>
      expect(api.put).toHaveBeenCalledWith('/api/projects/p1/tasks/t1', {
        title: 'Renamed',
        description: undefined,
      }),
    );
  });
});
