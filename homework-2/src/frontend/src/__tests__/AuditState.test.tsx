import { act, render, screen, waitFor } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { TicketProvider, useTickets } from '../context/TicketContext';
import { ToastProvider } from '../context/ToastContext';
import { getMockTickets, server } from './mswHandlers';
import type { CreateTicketPayload, TicketFilters } from '../types/ticket';

let context: ReturnType<typeof useTickets>;
function Harness() {
  context = useTickets();
  return <output data-testid="tickets">{JSON.stringify(context.state.tickets)}</output>;
}
async function setup() {
  render(<ToastProvider><TicketProvider><Harness /></TicketProvider></ToastProvider>);
  await waitFor(() => expect(context.state.loading).toBe(false));
  expect(context.state.tickets[0].subject).toBe('Cannot access 2FA login');
}
function deferred() {
  let resolve!: () => void;
  const promise = new Promise<void>(done => { resolve = done; });
  return { promise, resolve };
}
const payload: CreateTicketPayload = {
  customer_id: 'created', customer_email: 'new@example.com', customer_name: 'New User',
  subject: 'Invoice audit', description: 'Description for audit ticket.', category: 'billing_question',
  priority: 'high', status: 'new', auto_classify: false,
};

describe('audit state consistency', () => {
  it.each(['success', 'error'])('ignores obsolete list %s after newer filter results', async outcome => {
    await setup();
    const entered = deferred(); const release = deferred();
    const oldTicket = { ...getMockTickets()[0], subject: 'Obsolete response' };
    server.use(http.get('/tickets', async ({ request }) => {
      if (new URL(request.url).searchParams.get('category')) return HttpResponse.json([]);
      entered.resolve(); await release.promise;
      return outcome === 'error' ? HttpResponse.error() : HttpResponse.json([oldTicket]);
    }));
    let obsolete!: Promise<void>;
    act(() => { obsolete = context.fetchTickets(); });
    await entered.promise;
    act(() => context.setFilters({ category: 'billing_question', priority: '', status: '', search: '' }));
    await waitFor(() => expect(context.state.loading).toBe(false));
    expect(context.state.tickets).toEqual([]);
    await act(async () => { release.resolve(); await obsolete; });
    expect(context.state.tickets).toEqual([]);
    expect(context.state.error).toBeNull();
    expect(context.state.filters.category).toBe('billing_question');
    expect(screen.getByTestId('tickets')).toHaveTextContent('[]');
  });

  it('keeps create, edit, status changes and classification consistent with active filters', async () => {
    await setup();
    const filters: TicketFilters = { category: 'billing_question', priority: 'high', status: 'new', search: 'invoice audit' };
    act(() => context.setFilters(filters));
    await waitFor(() => expect(context.state.loading).toBe(false));
    expect(context.state.tickets).toEqual([]);
    let id = '';
    await act(async () => { id = (await context.createTicket({ ...payload, category: 'other' })).id; });
    expect(context.state.tickets).toEqual([]);
    await act(async () => { await context.updateTicket(id, { category: 'billing_question' }); });
    expect(context.state.tickets.map(t => [t.id, t.subject, t.category, t.priority, t.status])).toEqual([[id, 'Invoice audit', 'billing_question', 'high', 'new']]);
    await act(async () => { await context.updateTicket(id, { status: 'resolved' }); });
    expect(context.state.tickets).toEqual([]);
    await act(async () => { await context.updateTicket(id, { status: 'new' }); });
    expect(context.state.tickets.map(t => t.id)).toEqual([id]);
    await act(async () => { await context.autoClassifyTicket(id); });
    expect(context.state.tickets).toEqual([]);
    act(() => context.setFilters({ category: 'technical_issue', priority: 'urgent', status: '', search: '' }));
    await waitFor(() => expect(context.state.tickets.map(t => [t.id, t.category, t.priority])).toEqual([[id, 'technical_issue', 'urgent']]));
    await act(async () => { await context.updateTicket(id, { priority: 'low' }); });
    expect(context.state.tickets).toEqual([]);
    expect(context.state.filters).toEqual({ category: 'technical_issue', priority: 'urgent', status: '', search: '' });
  });

  it('ignores a list snapshot started before a mutation', async () => {
    await setup();
    const entered = deferred(); const release = deferred();
    const original = structuredClone(getMockTickets());
    let calls = 0;
    server.use(http.get('/tickets', async () => {
      if (++calls === 1) { entered.resolve(); await release.promise; return HttpResponse.json(original); }
      return HttpResponse.json(getMockTickets());
    }));
    let obsolete!: Promise<void>;
    act(() => { obsolete = context.fetchTickets(); });
    await entered.promise;
    await act(async () => { await context.updateTicket(original[0].id, { subject: 'Newest subject' }); });
    await act(async () => { release.resolve(); await obsolete; });
    expect(context.state.tickets.map(t => [t.id, t.subject])).toEqual([[original[0].id, 'Newest subject']]);
  });
});
