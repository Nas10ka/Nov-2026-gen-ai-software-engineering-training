import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import App from '../App';
import { server } from './mswHandlers';

describe('App End-to-End UI Flows (MSW)', () => {
  it('runs create -> detail -> auto-classify -> manual edit override -> filter -> delete', async () => {
    const user = userEvent.setup();
    render(<App />);

    await waitFor(() =>
      expect(screen.getAllByText('Cannot access 2FA login').length).toBeGreaterThan(0),
    );

    // Create new ticket
    await user.click(screen.getByRole('button', { name: '+ New Ticket' }));
    await user.type(screen.getByLabelText('Customer ID *'), 'CUST-900');
    await user.type(screen.getByLabelText('Customer Name *'), 'Bob Builder');
    await user.type(screen.getByLabelText('Customer Email *'), 'bob@example.com');
    await user.type(screen.getByLabelText('Subject *'), 'Server crash on checkout');
    await user.type(
      screen.getByLabelText('Description * (10–2000 chars)'),
      'Checkout throws error 500 whenever submitting payment.',
    );
    await user.click(screen.getByRole('button', { name: 'Create Ticket' }));

    await waitFor(() =>
      expect(screen.getAllByText('Server crash on checkout').length).toBeGreaterThan(0),
    );

    // Open detail drawer and run auto-classify
    await user.click(screen.getAllByText('Server crash on checkout')[0]);
    const drawer = await screen.findByRole('dialog', { name: 'Ticket Details' });

    await user.click(within(drawer).getByRole('button', { name: 'Run Auto-Classify' }));
    await waitFor(() => expect(within(drawer).getByText('92%')).toBeInTheDocument());

    // Edit ticket and override category
    await user.click(within(drawer).getByRole('button', { name: 'Edit Ticket' }));
    const editDialog = await screen.findByRole('dialog', { name: 'Edit Ticket' });
    await user.selectOptions(within(editDialog).getByLabelText('Category'), 'other');
    await user.click(within(editDialog).getByRole('button', { name: 'Save Changes' }));

    await waitFor(() => expect(within(drawer).getByText('Manual Override')).toBeInTheDocument());
    await user.click(within(drawer).getByLabelText('Close detail panel'));

    // Filter dropdowns (category, priority, status) & Search
    await user.selectOptions(screen.getByLabelText('Category'), 'technical_issue');
    await user.selectOptions(screen.getByLabelText('Priority'), 'urgent');
    await user.selectOptions(screen.getByLabelText('Status'), 'new');
    await user.type(screen.getByLabelText('Search'), 'checkout');
    await waitFor(() =>
      expect(screen.queryByText('Cannot access 2FA login')).not.toBeInTheDocument(),
    );

    await user.click(screen.getByRole('button', { name: 'Clear' }));
    await waitFor(() =>
      expect(screen.getAllByText('Cannot access 2FA login').length).toBeGreaterThan(0),
    );

    // Quick table row actions: Classify, View, Edit, Delete
    const classifyButtons = screen.getAllByRole('button', { name: 'Classify' });
    await user.click(classifyButtons[0]);
    const viewButtons = screen.getAllByRole('button', { name: 'View' });
    await user.click(viewButtons[0]);
    const reopenedDrawer = await screen.findByRole('dialog', { name: 'Ticket Details' });
    await user.click(within(reopenedDrawer).getByLabelText('Close detail panel'));

    const editButtons = screen.getAllByRole('button', { name: 'Edit' });
    await user.click(editButtons[0]);
    const quickEditDialog = await screen.findByRole('dialog', { name: 'Edit Ticket' });
    await user.click(within(quickEditDialog).getByRole('button', { name: 'Cancel' }));

    // Delete newly created ticket
    const deleteButtons = screen.getAllByRole('button', { name: 'Delete' });
    await user.click(deleteButtons[0]);
    await waitFor(() =>
      expect(screen.queryByText('Server crash on checkout')).not.toBeInTheDocument(),
    );
  });

  it('shows server unreachable banner when backend is down, handles offline/online events, and recovers on retry', async () => {
    server.use(http.get('/tickets', () => HttpResponse.error()));

    render(<App />);

    await waitFor(() =>
      expect(screen.getByTestId('connection-banner')).toHaveTextContent('Backend server unreachable'),
    );

    window.dispatchEvent(new Event('offline'));
    await waitFor(() =>
      expect(screen.getByTestId('connection-banner')).toHaveTextContent('Browser offline'),
    );

    server.resetHandlers();
    window.dispatchEvent(new Event('online'));

    await waitFor(() =>
      expect(screen.getAllByText('Cannot access 2FA login').length).toBeGreaterThan(0),
    );
    expect(screen.queryByTestId('connection-banner')).not.toBeInTheDocument();
  });
});
