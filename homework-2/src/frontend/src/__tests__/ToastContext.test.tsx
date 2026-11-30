import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ToastContainer } from '../components/ToastContainer';
import { ToastProvider, useToast } from '../context/ToastContext';

function ToastHarness() {
  const { addToast } = useToast();
  return (
    <div>
      <button type="button" onClick={() => addToast('success', 'Saved!', 200)}>
        Add Success
      </button>
      <button type="button" onClick={() => addToast('error', 'Failed!', 0)}>
        Add Sticky Error
      </button>
      <ToastContainer />
    </div>
  );
}

describe('ToastContext & ToastContainer', () => {
  it('displays, manually dismisses, and auto-dismisses toasts', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });

    render(
      <ToastProvider>
        <ToastHarness />
      </ToastProvider>,
    );

    await user.click(screen.getByText('Add Success'));
    expect(screen.getByText('Saved!')).toBeInTheDocument();

    act(() => {
      vi.advanceTimersByTime(250);
    });
    expect(screen.queryByText('Saved!')).not.toBeInTheDocument();

    await user.click(screen.getByText('Add Sticky Error'));
    expect(screen.getByRole('alert')).toHaveTextContent('Failed!');

    await user.click(screen.getByLabelText('Dismiss notification'));
    expect(screen.queryByText('Failed!')).not.toBeInTheDocument();

    vi.useRealTimers();
  });
});
