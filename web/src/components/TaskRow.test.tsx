import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { TaskRow } from './TaskRow';
import { api } from '../lib/api';
import type { TaskDto } from '../types';

// Mock the API client so no real requests are made; the mutations call these.
vi.mock('../lib/api', () => ({
  api: {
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
  createdAtUtc: '',
  updatedAtUtc: '',
};

function renderRow() {
  const client = new QueryClient({ defaultOptions: { mutations: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ul>
        <TaskRow task={task} projectId="p1" />
      </ul>
    </QueryClientProvider>,
  );
}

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
