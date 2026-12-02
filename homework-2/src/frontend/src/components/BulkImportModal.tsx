import { useEffect, useState, type ChangeEvent } from 'react';
import { ApiError } from '../api/ticketsApi';
import { useTickets } from '../context/TicketContext';
import type { BulkImportResult } from '../types/ticket';
import { computeUploadIdempotencyKey, isSupportedImportFile } from '../utils/validation';

interface BulkImportModalProps {
  isOpen: boolean;
  onClose: () => void;
}

const SESSION_KEY_PREFIX = 'supportdesk_upload_idem_';

export function BulkImportModal({ isOpen, onClose }: BulkImportModalProps) {
  const { importTickets } = useTickets();
  const [file, setFile] = useState<File | null>(null);
  const [autoClassify, setAutoClassify] = useState(true);
  const [uploading, setUploading] = useState(false);
  const [result, setResult] = useState<BulkImportResult | null>(null);
  const [errorMsg, setErrorMsg] = useState<string | null>(null);
  const [interruptedKey, setInterruptedKey] = useState<string | null>(null);

  useEffect(() => {
    if (!isOpen) {
      setResult(null);
      setErrorMsg(null);
      setInterruptedKey(null);
      setFile(null);
    }
  }, [isOpen]);

  if (!isOpen) {
    return null;
  }

  const handleFileChange = (e: ChangeEvent<HTMLInputElement>) => {
    setErrorMsg(null);
    setResult(null);
    setInterruptedKey(null);
    const picked = e.target.files?.[0] ?? null;
    if (!picked) {
      setFile(null);
      return;
    }
    if (!isSupportedImportFile(picked.name)) {
      setFile(null);
      setErrorMsg('Unsupported file type. Please choose a .csv, .json, or .xml file.');
      return;
    }
    setFile(picked);
  };

  const executeUpload = async (reuseKey?: string) => {
    if (!file) {
      setErrorMsg('Please select a CSV, JSON, or XML file first.');
      return;
    }

    setUploading(true);
    setErrorMsg(null);

    let storageId: string | undefined;
    let key: string | undefined;
    try {
      const identity = await computeUploadIdempotencyKey(file, autoClassify);
      storageId = `${SESSION_KEY_PREFIX}${identity}`;
      key = reuseKey ?? sessionStorage.getItem(storageId) ?? identity;
      sessionStorage.setItem(storageId, key);
      const summary = await importTickets(file, autoClassify, key);
      sessionStorage.removeItem(storageId);
      setInterruptedKey(null);
      setResult(summary);
    } catch (err) {
      if (err instanceof ApiError && (err.kind === 'NETWORK_UNREACHABLE' || err.kind === 'TIMEOUT')) {
        setInterruptedKey(key ?? null);
        setErrorMsg(
          'Connection interrupted during upload. Your file and idempotency key are preserved — retry safely without creating duplicates.',
        );
      } else if (err instanceof ApiError && err.kind === 'CONFLICT') {
        setInterruptedKey(key ?? null);
        setErrorMsg(
          'Upload is still finishing on the server. Wait a moment and click Retry Upload to retrieve the summary safely.',
        );
      } else {
        try { if (storageId) sessionStorage.removeItem(storageId); } catch { /* Surface the original failure below. */ }
        setInterruptedKey(null);
        setErrorMsg(err instanceof Error ? err.message : 'Bulk import failed.');
      }
    } finally {
      setUploading(false);
    }
  };

  const uploadLockedAfterSuccess = Boolean(result && result.failed === 0 && !interruptedKey);

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="Bulk Import Tickets"
      className="fixed inset-0 z-50 flex items-center justify-center bg-[#091E42]/50 p-4"
    >
      <div className="max-h-[90vh] w-full max-w-xl overflow-y-auto rounded-[4px] border border-[#DFE1E6] bg-white shadow-2xl">
        <div className="flex items-center justify-between border-b border-[#DFE1E6] px-6 py-4">
          <h2 className="text-lg font-bold text-[#172B4D]">Bulk Import Tickets</h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close bulk import modal"
            className="rounded-[3px] p-1.5 text-[#44546F] hover:bg-[#EBECF0]"
          >
            ✕
          </button>
        </div>

        <div className="space-y-4 p-6">
          <p className="text-sm text-[#44546F]">
            Upload a <strong>.csv</strong>, <strong>.json</strong>, or <strong>.xml</strong> ticket file. Uploads use deterministic idempotency keys and content fingerprinting to prevent duplicate tickets on network retries.
          </p>

          <label className="flex cursor-pointer flex-col items-center justify-center rounded-[4px] border-2 border-dashed border-[#DFE1E6] bg-[#F7F8F9] px-4 py-6 text-center transition hover:border-[#0C66E4] hover:bg-[#E9F2FF]/40">
            <span className="text-sm font-semibold text-[#172B4D]">
              {file ? `Selected: ${file.name} (${file.size} bytes)` : 'Choose CSV, JSON, or XML file'}
            </span>
            <span className="mt-1 text-xs text-[#626F86]">Click to browse from disk</span>
            <input
              type="file"
              disabled={uploading}
              accept=".csv,.json,.xml"
              onChange={handleFileChange}
              data-testid="bulk-import-file-input"
              className="sr-only"
            />
          </label>

          <label className="flex items-center gap-2 rounded-[4px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-2 text-sm text-[#172B4D]">
            <input
              type="checkbox"
              checked={autoClassify}
              onChange={(e) => { setAutoClassify(e.target.checked); setInterruptedKey(null); setResult(null); }}
              disabled={uploading}
              className="h-4 w-4 rounded border-[#DFE1E6] text-[#0C66E4]"
            />
            <span>Auto-classify imported tickets (category, priority &amp; confidence)</span>
          </label>

          {errorMsg && (
            <div
              role="alert"
              className={`rounded-[4px] border px-3.5 py-3 text-sm ${
                interruptedKey
                  ? 'border-[#F5CD47] bg-[#FFF7D6] text-[#7F5F01]'
                  : 'border-[#FFD5D2] bg-[#FFECEB] text-[#AE2E24]'
              }`}
            >
              <p>{errorMsg}</p>
              {interruptedKey && (
                <button
                  type="button"
                  disabled={uploading}
                  onClick={() => void executeUpload(interruptedKey)}
                  className="mt-2.5 rounded-[3px] bg-[#7F5F01] px-3 py-1.5 text-xs font-semibold text-white hover:bg-[#5E4600] disabled:opacity-50"
                >
                  {uploading ? 'Retrying...' : 'Retry Upload'}
                </button>
              )}
            </div>
          )}

          {result && (
            <div
              data-testid="import-summary"
              className="space-y-3 rounded-[4px] border border-[#DFE1E6] bg-[#F7F8F9] p-4"
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-sm font-bold text-[#172B4D]">Import Summary</h3>
                {result.idempotent_replay && (
                  <span className="rounded-[3px] bg-[#E9F2FF] px-2.5 py-0.5 text-xs font-semibold text-[#0055CC]">
                    Recovered Safely (0 Duplicates)
                  </span>
                )}
              </div>

              <div className="grid grid-cols-2 gap-2 text-center sm:grid-cols-4">
                <div className="rounded-[3px] border border-[#DFE1E6] bg-white p-2.5">
                  <div className="text-xs text-[#626F86]">Total</div>
                  <div className="text-lg font-bold text-[#172B4D]">{result.total_records}</div>
                </div>
                <div className="rounded-[3px] border border-[#BAF3DB] bg-white p-2.5">
                  <div className="text-xs text-[#216E4E]">Successful</div>
                  <div className="text-lg font-bold text-[#216E4E]">{result.successful}</div>
                </div>
                <div className="rounded-[3px] border border-[#FFD5D2] bg-white p-2.5">
                  <div className="text-xs text-[#C9372C]">Failed</div>
                  <div className="text-lg font-bold text-[#C9372C]">{result.failed}</div>
                </div>
                <div className="rounded-[3px] border border-[#F5CD47] bg-white p-2.5">
                  <div className="text-xs text-[#7F5F01]">Duplicates Skipped</div>
                  <div className="text-lg font-bold text-[#7F5F01]">
                    {result.skipped_duplicates}
                  </div>
                </div>
              </div>

              {result.errors.length > 0 && (
                <div className="max-h-40 overflow-y-auto rounded-[3px] border border-[#FFD5D2] bg-white p-3 text-xs">
                  <p className="mb-1.5 font-semibold text-[#AE2E24]">Row Validation Errors:</p>
                  <ul className="space-y-1 text-[#C9372C]">
                    {result.errors.map((rowErr) => (
                      <li key={rowErr.record_index}>
                        <strong>Record #{rowErr.record_index}:</strong> {rowErr.errors.join(' ')}
                      </li>
                    ))}
                  </ul>
                </div>
              )}
            </div>
          )}

          <div className="flex justify-end gap-2 border-t border-[#DFE1E6] pt-4">
            <button
              type="button"
              onClick={onClose}
              className="rounded-[3px] border border-[#DFE1E6] bg-white px-4 py-1.5 text-sm font-medium text-[#172B4D] hover:bg-[#F1F2F4]"
            >
              Close
            </button>
            <button
              type="button"
              disabled={!file || uploading || uploadLockedAfterSuccess}
              onClick={() => void executeUpload()}
              className="rounded-[3px] bg-[#0C66E4] px-5 py-1.5 text-sm font-semibold text-white hover:bg-[#0055CC] disabled:opacity-50"
            >
              {uploading ? 'Importing...' : 'Upload & Import'}
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
