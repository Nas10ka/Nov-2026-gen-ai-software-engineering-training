import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { TicketProvider, useTickets } from '../context/TicketContext';
import { ToastProvider } from '../context/ToastContext';
import { server } from './mswHandlers';

function ContextHarness() {
  const { state, setFilters, clearFilters, retryConnection } = useTickets();
  return (
    <div>
      <span data-testid="count">{state.tickets.length}</span>
      <span data-testid="status">{state.serverStatus}</span>
      <button type="button" onClick={() => setFilters({ ...state.filters, category: 'billing_question' })}>
        Filter Billing
      </button>
      <button type="button" onClick={clearFilters}>
        Reset Filters
      </button>
      <button type="button" onClick={() => void retryConnection()}>
        Retry
      </button>
    </div>
  );
}

describe('TicketContext', () => {
  it('loads tickets, filters, clears filters, and recovers from unreachable server', async () => {
    const user = userEvent.setup();
    render(
      <ToastProvider>
        <TicketProvider>
          <ContextHarness />
        </TicketProvider>
      </ToastProvider>,
    );

    await waitFor(() => expect(screen.getByTestId('count')).toHaveTextContent('1'));
    expect(screen.getByTestId('status')).toHaveTextContent('online');

    await user.click(screen.getByText('Filter Billing'));
    await waitFor(() => expect(screen.getByTestId('count')).toHaveTextContent('0'));

    await user.click(screen.getByText('Reset Filters'));
    await waitFor(() => expect(screen.getByTestId('count')).toHaveTextContent('1'));

    server.use(http.get('/health', () => HttpResponse.error()));
    await user.click(screen.getByText('Retry'));
    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('unreachable'));

    server.resetHandlers();
    await user.click(screen.getByText('Retry'));
    await waitFor(() => expect(screen.getByTestId('status')).toHaveTextContent('online'));
  });
});
