import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { NotFoundPage } from './NotFoundPage';

describe('NotFoundPage', () => {
  it('shows a 404 message and a link back to projects', () => {
    render(
      <MemoryRouter>
        <NotFoundPage />
      </MemoryRouter>,
    );

    expect(screen.getByText(/404/)).toBeTruthy();
    const link = screen.getByRole('link', { name: /projects/i });
    expect(link.getAttribute('href')).toBe('/projects');
  });
});
