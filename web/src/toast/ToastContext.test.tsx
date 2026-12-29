import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { ToastProvider, useToast } from './ToastContext';

function Trigger() {
  const toast = useToast();
  return (
    <>
      <button type="button" onClick={() => toast.success('Saved!')}>
        ok
      </button>
      <button type="button" onClick={() => toast.error('Boom')}>
        fail
      </button>
    </>
  );
}

function renderWithToasts() {
  return render(
    <ToastProvider>
      <Trigger />
    </ToastProvider>,
  );
}

describe('toasts', () => {
  it('shows a success toast as a polite status', async () => {
    const user = userEvent.setup();
    renderWithToasts();

    await user.click(screen.getByRole('button', { name: 'ok' }));

    const toast = await screen.findByRole('status');
    expect(toast.textContent).toContain('Saved!');
  });

  it('shows an error toast as an assertive alert', async () => {
    const user = userEvent.setup();
    renderWithToasts();

    await user.click(screen.getByRole('button', { name: 'fail' }));

    const toast = await screen.findByRole('alert');
    expect(toast.textContent).toContain('Boom');
  });

  it('dismisses a toast when its close button is clicked', async () => {
    const user = userEvent.setup();
    renderWithToasts();

    await user.click(screen.getByRole('button', { name: 'ok' }));
    await screen.findByRole('status');

    await user.click(screen.getByRole('button', { name: /dismiss notification/i }));

    expect(screen.queryByRole('status')).toBeNull();
  });

  it('throws when useToast is used outside a provider', () => {
    // React logs the render error; silence it for this expected throw.
    const spy = vi.spyOn(console, 'error').mockImplementation(() => {});
    function Bare() {
      useToast();
      return null;
    }

    expect(() => render(<Bare />)).toThrow(/ToastProvider/);

    spy.mockRestore();
  });
});
