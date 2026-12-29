import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ProjectHeader } from './ProjectHeader';
import { api } from '../lib/api';
import { ToastProvider } from '../toast/ToastContext';
import type { ProjectDto } from '../types';

vi.mock('../lib/api', () => ({
  api: {
    put: vi.fn().mockResolvedValue({}),
    del: vi.fn().mockResolvedValue(undefined),
  },
  ApiError: class ApiError extends Error {},
}));

const project: ProjectDto = {
  id: 'p1',
  name: 'My project',
  description: null,
  status: 'Active',
  taskCount: 0,
  doneCount: 0,
  overdueCount: 0,
  createdAtUtc: '',
  updatedAtUtc: '',
};

function renderHeader() {
  const client = new QueryClient({ defaultOptions: { mutations: { retry: false } } });
  return render(
    <QueryClientProvider client={client}>
      <ToastProvider>
        <MemoryRouter>
          <ProjectHeader project={project} />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  );
}

afterEach(() => vi.clearAllMocks());

describe('ProjectHeader', () => {
  it('saves a rename via PUT', async () => {
    const user = userEvent.setup();
    renderHeader();

    await user.click(screen.getByRole('button', { name: /edit/i }));
    const nameInput = screen.getByLabelText('Project name');
    await user.clear(nameInput);
    await user.type(nameInput, 'Renamed');
    await user.click(screen.getByRole('button', { name: /save/i }));

    await waitFor(() =>
      expect(api.put).toHaveBeenCalledWith('/api/projects/p1', {
        name: 'Renamed',
        description: undefined,
      }),
    );
  });

  it('deletes the project after the user confirms', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    const user = userEvent.setup();
    renderHeader();

    await user.click(screen.getByRole('button', { name: /delete/i }));

    await waitFor(() => expect(api.del).toHaveBeenCalledWith('/api/projects/p1'));
  });

  it('does not delete when the user cancels the confirm', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);
    const user = userEvent.setup();
    renderHeader();

    await user.click(screen.getByRole('button', { name: /delete/i }));

    expect(api.del).not.toHaveBeenCalled();
  });
});
