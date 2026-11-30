import type {
  BulkImportResult,
  ClassificationResponse,
  CreateTicketPayload,
  Ticket,
  TicketFilters,
  UpdateTicketPayload,
} from '../types/ticket';

export type ApiErrorKind =
  | 'NETWORK_UNREACHABLE'
  | 'TIMEOUT'
  | 'VALIDATION'
  | 'CONFLICT'
  | 'NOT_FOUND'
  | 'SERVER';

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status?: number;
  readonly details?: Record<string, string[]>;

  constructor(
    message: string,
    kind: ApiErrorKind,
    status?: number,
    details?: Record<string, string[]>,
  ) {
    super(message);
    this.name = 'ApiError';
    this.kind = kind;
    this.status = status;
    this.details = details;
  }
}

const API_BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '') ?? '';

function buildUrl(path: string): string {
  if (API_BASE) {
    return `${API_BASE}${path}`;
  }
  if (typeof window !== 'undefined' && window.location?.origin && window.location.origin !== 'null') {
    return `${window.location.origin}${path}`;
  }
  return path;
}

async function fetchWithTimeout(url: string, init: RequestInit, timeoutMs: number): Promise<Response> {
  const controller = new AbortController();
  let supportsSignal = true;
  try {
    // Detect jsdom AbortSignal vs Node/undici AbortSignal mismatch cleanly
    new Request(url, { signal: controller.signal });
  } catch {
    supportsSignal = false;
  }

  let timer: ReturnType<typeof setTimeout> | undefined;
  try {
    if (supportsSignal) {
      timer = setTimeout(() => controller.abort(), timeoutMs);
      return await fetch(url, { ...init, signal: controller.signal });
    }

    const timeoutPromise = new Promise<never>((_, reject) => {
      timer = setTimeout(() => reject(new DOMException('Timeout', 'AbortError')), timeoutMs);
    });
    return await Promise.race([fetch(url, init), timeoutPromise]);
  } finally {
    if (timer !== undefined) {
      clearTimeout(timer);
    }
  }
}

async function request<T>(path: string, init: RequestInit = {}, timeoutMs = 15000): Promise<T> {
  try {
    const response = await fetchWithTimeout(buildUrl(path), init, timeoutMs);

    if (!response.ok) {
      let body: { error?: string; details?: Record<string, string[]> } | null = null;
      try {
        body = (await response.json()) as { error?: string; details?: Record<string, string[]> };
      } catch {
        body = null;
      }

      const msg = body?.error || `Request failed with status ${response.status}.`;
      if (response.status === 400) {
        throw new ApiError(msg, 'VALIDATION', 400, body?.details);
      }
      if (response.status === 404) {
        throw new ApiError(msg, 'NOT_FOUND', 404);
      }
      if (response.status === 409) {
        throw new ApiError(msg, 'CONFLICT', 409);
      }
      if (response.status === 502 || response.status === 503 || response.status === 504) {
        throw new ApiError('Backend server is temporarily unavailable.', 'NETWORK_UNREACHABLE', response.status);
      }
      throw new ApiError(msg, 'SERVER', response.status, body?.details);
    }

    if (response.status === 204) {
      return undefined as T;
    }

    return (await response.json()) as T;
  } catch (err) {
    if (err instanceof ApiError) {
      throw err;
    }
    if (err instanceof DOMException && err.name === 'AbortError') {
      throw new ApiError('Request timed out. Check your connection or backend server.', 'TIMEOUT');
    }
    throw new ApiError(
      'Unable to reach the support ticket server. Verify the backend is running and your network is connected.',
      'NETWORK_UNREACHABLE',
    );
  }
}

export const ticketsApi = {
  checkHealth(): Promise<{ status: string; timestamp: string }> {
    return request('/health', { method: 'GET' }, 5000);
  },

  list(filters?: Partial<TicketFilters>): Promise<Ticket[]> {
    const params = new URLSearchParams();
    if (filters?.category) params.set('category', filters.category);
    if (filters?.priority) params.set('priority', filters.priority);
    if (filters?.status) params.set('status', filters.status);
    if (filters?.search?.trim()) params.set('search', filters.search.trim());
    const qs = params.toString();
    return request<Ticket[]>(`/tickets${qs ? `?${qs}` : ''}`, { method: 'GET' });
  },

  getById(id: string): Promise<Ticket> {
    return request<Ticket>(`/tickets/${encodeURIComponent(id)}`, { method: 'GET' });
  },

  create(payload: CreateTicketPayload): Promise<Ticket> {
    const qs = payload.auto_classify ? '?auto_classify=true' : '';
    return request<Ticket>(`/tickets${qs}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    });
  },

  update(id: string, payload: UpdateTicketPayload): Promise<Ticket> {
    return request<Ticket>(`/tickets/${encodeURIComponent(id)}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    });
  },

  delete(id: string): Promise<void> {
    return request<void>(`/tickets/${encodeURIComponent(id)}`, { method: 'DELETE' });
  },

  autoClassify(id: string): Promise<ClassificationResponse> {
    return request<ClassificationResponse>(`/tickets/${encodeURIComponent(id)}/auto-classify`, {
      method: 'POST',
    });
  },

  importFile(
    file: File,
    autoClassify: boolean,
    idempotencyKey: string,
  ): Promise<BulkImportResult> {
    const formData = new FormData();
    formData.append('file', file);
    const qs = autoClassify ? '?auto_classify=true' : '';
    return request<BulkImportResult>(
      `/tickets/import${qs}`,
      {
        method: 'POST',
        headers: {
          'Idempotency-Key': idempotencyKey,
        },
        body: formData,
      },
      60000,
    );
  },
};
