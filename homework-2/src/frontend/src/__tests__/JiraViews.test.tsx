import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import App from '../App';

describe('Jira Service Management Views (Sidebar, Board, Status Transition)', () => {
  it('switches between List and Board views, filters via Queues sidebar, and transitions status on board & drawer', async () => {
    const user = userEvent.setup();
    render(<App />);

    await waitFor(() =>
      expect(screen.getAllByText('Cannot access 2FA login').length).toBeGreaterThan(0),
    );

    // Queue preset: Resolved (empty initially)
    await user.click(screen.getByRole('button', { name: 'Resolved' }));
    await waitFor(() =>
      expect(screen.getByText('No tickets match your current queue.')).toBeInTheDocument(),
    );

    // Back to All open & closed
    await user.click(screen.getByRole('button', { name: 'All open & closed' }));
    await waitFor(() =>
      expect(screen.getAllByText('Cannot access 2FA login').length).toBeGreaterThan(0),
    );

    // Switch to Board view
    await user.click(screen.getByRole('button', { name: /Board view/i }));
    const board = await screen.findByTestId('jira-board');
    expect(within(board).getByText('SUP-1111')).toBeInTheDocument();

    // Transition status directly on Board card
    await user.selectOptions(within(board).getByLabelText('Move SUP-1111 status'), 'in_progress');
    await waitFor(() =>
      expect(within(board).getByLabelText('In Progress column')).toHaveTextContent(
        'Cannot access 2FA login',
      ),
    );

    // Open drawer and transition status via drawer dropdown
    await user.click(within(board).getByText('Cannot access 2FA login'));
    const drawer = await screen.findByRole('dialog', { name: 'Ticket Details' });
    await user.selectOptions(within(drawer).getByLabelText('Transition issue status'), 'resolved');
    await waitFor(() => expect(within(drawer).getByText('RESOLVED')).toBeInTheDocument());
  });
});
