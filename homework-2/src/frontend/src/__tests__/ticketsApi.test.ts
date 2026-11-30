import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { ApiError, ticketsApi } from '../api/ticketsApi';
import { server } from './mswHandlers';

describe('ticketsApi client', () => {
  it('checks health endpoint', async () => {
    const health = await ticketsApi.checkHealth();
    expect(health.status).toBe('ok');
  });

  it('lists tickets with query parameters', async () => {
    const list = await ticketsApi.list({
      category: 'account_access',
      priority: 'urgent',
      status: 'new',
      search: '2FA',
    });
    expect(list).toHaveLength(1);
    expect(list[0].customer_email).toBe('alice@example.com');
  });

  it('handles 204 No Content on delete cleanly', async () => {
    await expect(
      ticketsApi.delete('11111111-1111-1111-1111-111111111111'),
    ).resolves.toBeUndefined();
  });

  it('parses structured 400 validation errors', async () => {
    server.use(
      http.post('/tickets', () =>
        HttpResponse.json(
          { error: 'Validation failed.', details: { customer_email: ['Invalid email'] } },
          { status: 400 },
        ),
      ),
    );

    await expect(
      ticketsApi.create({
        customer_id: 'C1',
        customer_email: 'bad',
        customer_name: 'Bad',
        subject: 'Subj',
        description: 'Valid description 10+',
      }),
    ).rejects.toMatchObject({
      kind: 'VALIDATION',
      status: 400,
      details: { customer_email: ['Invalid email'] },
    });
  });

  it('maps 404, 409 conflict, 503 unreachable, and network errors accurately', async () => {
    server.use(http.get('/tickets/missing', () => HttpResponse.json({ error: 'Not found' }, { status: 404 })));
    await expect(ticketsApi.getById('missing')).rejects.toMatchObject({ kind: 'NOT_FOUND', status: 404 });

    server.use(http.post('/tickets/import', () => HttpResponse.json({ error: 'Busy' }, { status: 409 })));
    const file = new File(['x'], 't.csv', { type: 'text/csv' });
    await expect(ticketsApi.importFile(file, true, 'key-1')).rejects.toMatchObject({
      kind: 'CONFLICT',
      status: 409,
    });

    server.use(http.get('/health', () => new HttpResponse(null, { status: 503 })));
    await expect(ticketsApi.checkHealth()).rejects.toMatchObject({
      kind: 'NETWORK_UNREACHABLE',
      status: 503,
    });

    server.use(http.get('/health', () => HttpResponse.error()));
    await expect(ticketsApi.checkHealth()).rejects.toBeInstanceOf(ApiError);
  });
});
