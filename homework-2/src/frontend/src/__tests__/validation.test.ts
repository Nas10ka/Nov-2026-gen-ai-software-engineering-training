import { describe, expect, it } from 'vitest';
import {
  computeUploadIdempotencyKey,
  isSupportedImportFile,
  parseTags,
  toCreatePayload,
  validateTicketForm,
  type TicketFormValues,
} from '../utils/validation';

function baseValues(overrides: Partial<TicketFormValues> = {}): TicketFormValues {
  return {
    customer_id: 'CUST-101',
    customer_email: 'jane@example.com',
    customer_name: 'Jane Doe',
    subject: 'Cannot access dashboard',
    description: 'Getting HTTP 500 server error whenever loading analytics.',
    category: 'technical_issue',
    priority: 'high',
    status: 'new',
    assigned_to: 'agent_sam',
    tagsText: 'login, 2fa; login',
    source: 'web_form',
    browser: 'Chrome 130',
    device_type: 'desktop',
    auto_classify: true,
    ...overrides,
  };
}

describe('validation utilities', () => {
  it('accepts valid ticket form values', () => {
    expect(validateTicketForm(baseValues())).toEqual({});
  });

  it('rejects invalid emails and required blanks', () => {
    const errors = validateTicketForm(
      baseValues({
        customer_id: '  ',
        customer_email: 'not-an-email',
        customer_name: '',
      }),
    );
    expect(errors.customer_id).toBeDefined();
    expect(errors.customer_email).toBeDefined();
    expect(errors.customer_name).toBeDefined();
  });

  it('enforces subject length boundaries (1-200)', () => {
    expect(validateTicketForm(baseValues({ subject: '' })).subject).toBeDefined();
    expect(validateTicketForm(baseValues({ subject: 'A' })).subject).toBeUndefined();
    expect(validateTicketForm(baseValues({ subject: 'A'.repeat(200) })).subject).toBeUndefined();
    expect(validateTicketForm(baseValues({ subject: 'A'.repeat(201) })).subject).toBeDefined();
  });

  it('enforces description length boundaries (10-2000)', () => {
    expect(validateTicketForm(baseValues({ description: '' })).description).toBeDefined();
    expect(validateTicketForm(baseValues({ description: '123456789' })).description).toBeDefined();
    expect(validateTicketForm(baseValues({ description: '1234567890' })).description).toBeUndefined();
    expect(validateTicketForm(baseValues({ description: 'D'.repeat(2000) })).description).toBeUndefined();
    expect(validateTicketForm(baseValues({ description: 'D'.repeat(2001) })).description).toBeDefined();
  });

  it('validates enum fields', () => {
    const errors = validateTicketForm(
      baseValues({
        category: 'bad',
        priority: 'p0',
        status: 'archived',
        source: 'fax',
        device_type: 'watch',
      }),
    );
    expect(errors.category).toBeDefined();
    expect(errors.priority).toBeDefined();
    expect(errors.status).toBeDefined();
    expect(errors.source).toBeDefined();
    expect(errors.device_type).toBeDefined();
  });

  it('splits, trims, and deduplicates tags case-insensitively', () => {
    expect(parseTags('login, 2fa; LOGIN , , billing')).toEqual(['login', '2fa', 'billing']);
  });

  it('converts form values to CreateTicketPayload cleanly', () => {
    const payload = toCreatePayload(baseValues({ assigned_to: '  ', browser: '' }));
    expect(payload.assigned_to).toBeNull();
    expect(payload.metadata?.browser).toBe('Unknown');
    expect(payload.tags).toEqual(['login', '2fa']);
  });

  it('checks supported import extensions', () => {
    expect(isSupportedImportFile('tickets.CSV')).toBe(true);
    expect(isSupportedImportFile('tickets.json')).toBe(true);
    expect(isSupportedImportFile('tickets.xml')).toBe(true);
    expect(isSupportedImportFile('tickets.txt')).toBe(false);
  });

  it('computes deterministic upload idempotency keys', async () => {
    const file = new File(['a,b,c'], 'tickets.csv', { type: 'text/csv' });
    const k1 = await computeUploadIdempotencyKey(file, true);
    const k2 = await computeUploadIdempotencyKey(file, true);
    const k3 = await computeUploadIdempotencyKey(file, false);
    expect(k1).toBe(k2);
    expect(k1).not.toBe(k3);
    expect(k1.length).toBeGreaterThan(10);
  });
});
