import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { describe, expect, it, vi } from 'vitest';
import { BulkImportModal } from '../components/BulkImportModal';
import { TicketProvider } from '../context/TicketContext';
import { ToastProvider } from '../context/ToastContext';
import { server } from './mswHandlers';
import * as validation from '../utils/validation';

describe('BulkImportModal', () => {
  it('rejects unsupported file extensions and recovers safely with identical Idempotency-Key after mid-upload network drop', async () => {
    const user = userEvent.setup();
    const onClose = vi.fn();

    render(
      <ToastProvider>
        <TicketProvider>
          <BulkImportModal isOpen onClose={onClose} />
        </TicketProvider>
      </ToastProvider>,
    );

    const input = screen.getByTestId('bulk-import-file-input');

    // Unsupported file
    const badFile = new File(['hello'], 'notes.txt', { type: 'text/plain' });
    fireEvent.change(input, { target: { files: [badFile] } });
    expect(screen.getByRole('alert')).toHaveTextContent('Unsupported file type');

    // Valid CSV file
    const csvFile = new File(
      ['customer_id,customer_email,customer_name,subject,description\nC1,a@b.com,User,Subj,Description 10+ chars.'],
      'batch.csv',
      { type: 'text/csv' },
    );
    fireEvent.change(input, { target: { files: [csvFile] } });

    const seenKeys: string[] = [];
    let attempt = 0;

    // First attempt: server processes upload or connection drops right before response arrives
    server.use(
      http.post('/tickets/import', ({ request }) => {
        attempt++;
        seenKeys.push(request.headers.get('Idempotency-Key') ?? '');
        if (attempt === 1) {
          return HttpResponse.error();
        }
        return HttpResponse.json(
          {
            total_records: 1,
            successful: 1,
            failed: 0,
            skipped_duplicates: 0,
            idempotent_replay: true,
            imported_ticket_ids: ['44444444-4444-4444-4444-444444444444'],
            errors: [],
          },
          { status: 200, headers: { 'X-Idempotent-Replay': 'true' } },
        );
      }),
    );

    await user.click(screen.getByRole('button', { name: 'Upload & Import' }));
    await waitFor(() =>
      expect(screen.getByRole('alert')).toHaveTextContent('Connection interrupted during upload'),
    );

    // Retry safely -> sends IDENTICAL Idempotency-Key and shows replay recovery badge
    await user.click(screen.getByRole('button', { name: 'Retry Upload' }));
    await waitFor(() => expect(screen.getByTestId('import-summary')).toBeInTheDocument());

    expect(seenKeys).toHaveLength(2);
    expect(seenKeys[0]).toBeTruthy();
    expect(seenKeys[1]).toBe(seenKeys[0]);
    expect(screen.getByText('Recovered Safely (0 Duplicates)')).toBeInTheDocument();
  });

  it('displays partial row validation errors cleanly', async () => {
    const user = userEvent.setup();
    render(
      <ToastProvider>
        <TicketProvider>
          <BulkImportModal isOpen onClose={vi.fn()} />
        </TicketProvider>
      </ToastProvider>,
    );

    server.use(
      http.post('/tickets/import', () =>
        HttpResponse.json({
          total_records: 3,
          successful: 1,
          failed: 2,
          skipped_duplicates: 0,
          idempotent_replay: false,
          imported_ticket_ids: ['1'],
          errors: [
            { record_index: 2, errors: ['Invalid email address.'] },
            { record_index: 3, errors: ['Description too short.'] },
          ],
        }),
      ),
    );

    const file = new File(['[]'], 'invalid.json', { type: 'application/json' });
    fireEvent.change(screen.getByTestId('bulk-import-file-input'), { target: { files: [file] } });
    await user.click(screen.getByRole('checkbox'));
    await user.click(screen.getByRole('button', { name: 'Upload & Import' }));

    await waitFor(() => expect(screen.getByText('Row Validation Errors:')).toBeInTheDocument());
    expect(screen.getByText(/Record #2:/)).toBeInTheDocument();
    expect(screen.getByText(/Invalid email address./)).toBeInTheDocument();

    // Test 409 conflict mid-import retry state
    server.use(
      http.post('/tickets/import', () =>
        HttpResponse.json({ error: 'In progress' }, { status: 409 }),
      ),
    );
    await user.click(screen.getByRole('button', { name: 'Upload & Import' }));
    await waitFor(() =>
      expect(screen.getByRole('alert')).toHaveTextContent('Upload is still finishing on the server'),
    );
  });
  it('uses different recovery keys for same name and size with different bytes', async () => {
    const user = userEvent.setup();
    render(<ToastProvider><TicketProvider><BulkImportModal isOpen onClose={vi.fn()} /></TicketProvider></ToastProvider>);
    const keys: string[] = [];
    server.use(http.post('/tickets/import', ({ request }) => {
      keys.push(request.headers.get('Idempotency-Key')!);
      return HttpResponse.error();
    }));
    for (const bytes of ['[1]', '[2]']) {
      fireEvent.change(screen.getByTestId('bulk-import-file-input'), { target: { files: [new File([bytes], 'same.json')] } });
      await user.click(screen.getByRole('button', { name: 'Upload & Import' }));
      await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Connection interrupted'));
    }
    expect(keys).toHaveLength(2);
    expect(keys[0]).not.toBe(keys[1]);
  });

  it.each(['hash', 'read', 'storage', 'setStorage', 'removeStorage'])('resets uploading after %s failure and allows retry', async failure => {
    const user = userEvent.setup();
    render(<ToastProvider><TicketProvider><BulkImportModal isOpen onClose={vi.fn()} /></TicketProvider></ToastProvider>);
    const file = new File(['[]'], 'same.json');
    if (failure === 'read') Object.defineProperty(file, 'arrayBuffer', { value: vi.fn()
      .mockRejectedValueOnce(new Error('Read failed')).mockResolvedValue(new TextEncoder().encode('[]').buffer) });
    fireEvent.change(screen.getByTestId('bulk-import-file-input'), { target: { files: [file] } });
    const originalStorage = globalThis.sessionStorage;
    if (failure.includes('Storage') || failure === 'storage') vi.stubGlobal('sessionStorage', {
      getItem: failure === 'storage' ? vi.fn().mockImplementationOnce(() => { throw new Error('Storage failed'); }).mockReturnValue(null) : vi.fn().mockReturnValue(null),
      setItem: failure === 'setStorage' ? vi.fn().mockImplementationOnce(() => { throw new Error('Storage failed'); }) : vi.fn(),
      removeItem: failure === 'removeStorage' ? vi.fn().mockImplementationOnce(() => { throw new Error('Storage failed'); }) : vi.fn(), clear: vi.fn(),
    });
    const spy = failure === 'hash'
      ? vi.spyOn(validation, 'computeUploadIdempotencyKey').mockRejectedValueOnce(new Error('Hash failed'))
      : null;
    try {
      await user.click(screen.getByRole('button', { name: 'Upload & Import' }));
      await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent(failure === 'hash' ? 'Hash failed' : failure === 'read' ? 'Read failed' : 'Storage failed'));
      expect(screen.getByRole('button', { name: 'Upload & Import' })).toBeEnabled();
      await user.click(screen.getByRole('button', { name: 'Upload & Import' }));
      await waitFor(() => expect(screen.getByTestId('import-summary')).toBeInTheDocument());
    } finally { spy?.mockRestore(); vi.stubGlobal('sessionStorage', originalStorage); }
  });

});
