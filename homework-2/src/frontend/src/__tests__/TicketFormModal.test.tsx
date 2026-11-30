import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import { TicketFormModal } from '../components/TicketFormModal';
import { TicketProvider } from '../context/TicketContext';
import { ToastProvider } from '../context/ToastContext';
import { server } from './mswHandlers';

describe('TicketFormModal', () => {
  it('validates client-side boundaries, preserves inputs on server failure, and creates valid tickets', async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();

    render(
      <ToastProvider>
        <TicketProvider>
          <TicketFormModal isOpen editingTicket={null} onClose={onClose} />
        </TicketProvider>
      </ToastProvider>,
    );

    // Submit empty form -> shows validation messages
    await user.click(screen.getByRole('button', { name: 'Create Ticket' }));
    expect(screen.getByText('Customer ID is required.')).toBeInTheDocument();
    expect(screen.getByText('Customer email is required.')).toBeInTheDocument();

    // Fill all fields including dropdowns, tags, metadata, and toggle auto-classify
    await user.type(screen.getByLabelText('Customer ID *'), 'CUST-555');
    await user.type(screen.getByLabelText('Customer Name *'), 'Sam Smith');
    await user.type(screen.getByLabelText('Customer Email *'), 'sam@example.com');
    await user.type(screen.getByLabelText('Subject *'), 'Invoice double charge');
    await user.type(
      screen.getByLabelText('Description * (10–2000 chars)'),
      'We were charged twice for our monthly subscription invoice.',
    );
    await user.selectOptions(screen.getByLabelText('Category'), 'billing_question');
    await user.selectOptions(screen.getByLabelText('Priority'), 'high');
    await user.selectOptions(screen.getByLabelText('Status'), 'in_progress');
    await user.type(screen.getByLabelText('Assigned Agent'), 'agent_mia');
    await user.type(screen.getByLabelText('Tags (comma or semicolon separated)'), 'billing, refund');
    await user.selectOptions(screen.getByLabelText('Source'), 'email');
    await user.selectOptions(screen.getByLabelText('Device Type'), 'mobile');
    await user.clear(screen.getByLabelText('Browser'));
    await user.type(screen.getByLabelText('Browser'), 'Safari 18');
    await user.click(screen.getByRole('checkbox'));

    // Server returns 400 validation details -> maps inline field errors
    server.use(
      http.post('/tickets', () =>
        HttpResponse.json(
          { error: 'Validation failed.', details: { subject: ['Subject rejected by server.'] } },
          { status: 400 },
        ),
      ),
    );
    await user.click(screen.getByRole('button', { name: 'Create Ticket' }));
    await waitFor(() => expect(screen.getByText('Subject rejected by server.')).toBeInTheDocument());

    // Simulate server down -> form stays open and inputs remain intact
    server.use(http.post('/tickets', () => HttpResponse.error()));
    await user.click(screen.getByRole('button', { name: 'Create Ticket' }));
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Unable to reach'));
    expect(screen.getByLabelText('Customer ID *')).toHaveValue('CUST-555');
    expect(onClose).not.toHaveBeenCalled();

    // Server recovers -> retry succeeds and closes modal
    server.resetHandlers();
    await user.click(screen.getByRole('button', { name: 'Create Ticket' }));
    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });
});
