import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import type {
  BulkImportResult,
  ClassificationResponse,
  CreateTicketPayload,
  Ticket,
  UpdateTicketPayload,
} from '../types/ticket';

const INITIAL_TICKET: Ticket = {
  id: '11111111-1111-1111-1111-111111111111',
  customer_id: 'CUST-001',
  customer_email: 'alice@example.com',
  customer_name: 'Alice Johnson',
  subject: 'Cannot access 2FA login',
  description: 'Locked out of account after resetting two-factor authentication.',
  category: 'account_access',
  priority: 'urgent',
  status: 'new',
  created_at: '2026-11-27T10:00:00Z',
  updated_at: '2026-11-27T10:00:00Z',
  resolved_at: null,
  assigned_to: 'agent_sam',
  tags: ['login', '2fa'],
  metadata: {
    source: 'web_form',
    browser: 'Chrome 130',
    device_type: 'desktop',
  },
  classification_confidence: 0.89,
  classification_reasoning: "Classified as 'account_access' with 'urgent' priority.",
  classification_keywords: ['2fa', 'login', 'cannot access'],
  classification_overridden: false,
};

let ticketsStore: Ticket[] = [{ ...INITIAL_TICKET }];
let seenIdempotencyKeys = new Map<string, BulkImportResult>();

export function resetMockStore(seed: Ticket[] = [{ ...INITIAL_TICKET }]) {
  ticketsStore = seed.map((t) => ({ ...t, tags: [...t.tags], metadata: { ...t.metadata } }));
  seenIdempotencyKeys = new Map();
}

export function getMockTickets(): Ticket[] {
  return ticketsStore;
}

export const handlers = [
  http.get('/health', () =>
    HttpResponse.json({ status: 'ok', timestamp: new Date().toISOString() }),
  ),

  http.get('/tickets', ({ request }) => {
    const url = new URL(request.url);
    const category = url.searchParams.get('category');
    const priority = url.searchParams.get('priority');
    const status = url.searchParams.get('status');
    const search = url.searchParams.get('search')?.toLowerCase();

    const filtered = ticketsStore.filter((t) => {
      if (category && t.category !== category) return false;
      if (priority && t.priority !== priority) return false;
      if (status && t.status !== status) return false;
      if (
        search &&
        !t.subject.toLowerCase().includes(search) &&
        !t.description.toLowerCase().includes(search) &&
        !t.customer_name.toLowerCase().includes(search)
      ) {
        return false;
      }
      return true;
    });

    return HttpResponse.json(filtered);
  }),

  http.get('/tickets/:id', ({ params }) => {
    const found = ticketsStore.find((t) => t.id === params.id);
    if (!found) {
      return HttpResponse.json({ error: 'Ticket not found' }, { status: 404 });
    }
    return HttpResponse.json(found);
  }),

  http.post('/tickets', async ({ request }) => {
    const body = (await request.json()) as CreateTicketPayload;
    const url = new URL(request.url);
    const autoClassify = url.searchParams.get('auto_classify') === 'true' || body.auto_classify;
    const now = new Date().toISOString();
    const created: Ticket = {
      id: `22222222-2222-2222-2222-${String(ticketsStore.length + 1).padStart(12, '0')}`,
      customer_id: body.customer_id,
      customer_email: body.customer_email,
      customer_name: body.customer_name,
      subject: body.subject,
      description: body.description,
      category: autoClassify ? 'billing_question' : (body.category ?? 'other'),
      priority: autoClassify ? 'high' : (body.priority ?? 'medium'),
      status: body.status ?? 'new',
      created_at: now,
      updated_at: now,
      resolved_at: body.status === 'resolved' ? now : null,
      assigned_to: body.assigned_to ?? null,
      tags: body.tags ?? [],
      metadata: {
        source: body.metadata?.source ?? 'api',
        browser: body.metadata?.browser ?? 'Unknown',
        device_type: body.metadata?.device_type ?? 'desktop',
      },
      classification_confidence: autoClassify ? 0.85 : null,
      classification_reasoning: autoClassify ? 'Auto-classified on creation.' : null,
      classification_keywords: autoClassify ? ['invoice'] : [],
      classification_overridden: false,
    };
    ticketsStore = [created, ...ticketsStore];
    return HttpResponse.json(created, { status: 201 });
  }),

  http.put('/tickets/:id', async ({ params, request }) => {
    const body = (await request.json()) as UpdateTicketPayload;
    const idx = ticketsStore.findIndex((t) => t.id === params.id);
    if (idx === -1) {
      return HttpResponse.json({ error: 'Ticket not found' }, { status: 404 });
    }
    const existing = ticketsStore[idx];
    const now = new Date().toISOString();
    const updated: Ticket = {
      ...existing,
      ...body,
      assigned_to: body.clear_assigned_to ? null : (body.assigned_to ?? existing.assigned_to),
      metadata: body.metadata ? { ...existing.metadata, ...body.metadata } : existing.metadata,
      updated_at: now,
      resolved_at:
        body.status === 'resolved' && existing.status !== 'resolved' ? now : existing.resolved_at,
      classification_overridden:
        (body.category && body.category !== existing.category) ||
        (body.priority && body.priority !== existing.priority)
          ? true
          : existing.classification_overridden,
    };
    ticketsStore[idx] = updated;
    return HttpResponse.json(updated);
  }),

  http.delete('/tickets/:id', ({ params }) => {
    const before = ticketsStore.length;
    ticketsStore = ticketsStore.filter((t) => t.id !== params.id);
    if (ticketsStore.length === before) {
      return HttpResponse.json({ error: 'Not found' }, { status: 404 });
    }
    return new HttpResponse(null, { status: 204 });
  }),

  http.post('/tickets/:id/auto-classify', ({ params }) => {
    const idx = ticketsStore.findIndex((t) => t.id === params.id);
    if (idx === -1) {
      return HttpResponse.json({ error: 'Ticket not found' }, { status: 404 });
    }
    const response: ClassificationResponse = {
      ticket_id: String(params.id),
      category: 'technical_issue',
      priority: 'urgent',
      confidence: 0.92,
      reasoning: "Classified as 'technical_issue' based on matched keywords: error, 500.",
      keywords_found: ['error', '500'],
      classified_at: new Date().toISOString(),
    };
    ticketsStore[idx] = {
      ...ticketsStore[idx],
      category: response.category,
      priority: response.priority,
      classification_confidence: response.confidence,
      classification_reasoning: response.reasoning,
      classification_keywords: response.keywords_found,
      classification_overridden: false,
    };
    return HttpResponse.json(response);
  }),

  http.post('/tickets/import', async ({ request }) => {
    const key = request.headers.get('Idempotency-Key');
    if (key && seenIdempotencyKeys.has(key)) {
      const cached = seenIdempotencyKeys.get(key)!;
      return HttpResponse.json(
        { ...cached, idempotent_replay: true },
        { status: 200, headers: { 'X-Idempotent-Replay': 'true' } },
      );
    }

    const summary: BulkImportResult = {
      total_records: 2,
      successful: 2,
      failed: 0,
      skipped_duplicates: 0,
      idempotent_replay: false,
      imported_ticket_ids: ['33333333-3333-3333-3333-333333333331', '33333333-3333-3333-3333-333333333332'],
      errors: [],
    };
    if (key) {
      seenIdempotencyKeys.set(key, summary);
    }
    return HttpResponse.json(summary);
  }),
];

export const server = setupServer(...handlers);
