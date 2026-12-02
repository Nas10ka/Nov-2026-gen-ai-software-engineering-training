import {
  CATEGORIES,
  DEVICE_TYPES,
  PRIORITIES,
  SOURCES,
  STATUSES,
  type CreateTicketPayload,
} from '../types/ticket';

export interface TicketFormValues {
  customer_id: string;
  customer_email: string;
  customer_name: string;
  subject: string;
  description: string;
  category: string;
  priority: string;
  status: string;
  assigned_to: string;
  tagsText: string;
  source: string;
  browser: string;
  device_type: string;
  auto_classify: boolean;
}

export type ValidationErrors = Partial<Record<keyof TicketFormValues, string>>;

const EMAIL_REGEX = /^[^@\s]+@[^@\s]+\.[^@\s]{2,}$/;

export function validateTicketForm(values: TicketFormValues): ValidationErrors {
  const errors: ValidationErrors = {};

  if (!values.customer_id.trim()) {
    errors.customer_id = 'Customer ID is required.';
  }

  const email = values.customer_email.trim();
  if (!email) {
    errors.customer_email = 'Customer email is required.';
  } else if (!EMAIL_REGEX.test(email)) {
    errors.customer_email = 'Enter a valid email address (e.g. user@example.com).';
  }

  if (!values.customer_name.trim()) {
    errors.customer_name = 'Customer name is required.';
  }

  const subject = values.subject.trim();
  if (!subject) {
    errors.subject = 'Subject is required.';
  } else if (subject.length > 200) {
    errors.subject = `Subject must be 200 characters or fewer (currently ${subject.length}).`;
  }

  const description = values.description.trim();
  if (!description) {
    errors.description = 'Description is required.';
  } else if (description.length < 10) {
    errors.description = `Description must be at least 10 characters (currently ${description.length}).`;
  } else if (description.length > 2000) {
    errors.description = `Description must be 2000 characters or fewer (currently ${description.length}).`;
  }

  if (!CATEGORIES.some((c) => c.value === values.category)) {
    errors.category = 'Select a valid category.';
  }

  if (!PRIORITIES.some((p) => p.value === values.priority)) {
    errors.priority = 'Select a valid priority.';
  }

  if (!STATUSES.some((s) => s.value === values.status)) {
    errors.status = 'Select a valid status.';
  }

  if (!SOURCES.some((s) => s.value === values.source)) {
    errors.source = 'Select a valid source.';
  }

  if (!DEVICE_TYPES.some((d) => d.value === values.device_type)) {
    errors.device_type = 'Select a valid device type.';
  }

  return errors;
}

export function parseTags(tagsText: string): string[] {
  const seen = new Set<string>();
  const result: string[] = [];
  for (const part of tagsText.split(/[,;]/)) {
    const trimmed = part.trim();
    if (trimmed && !seen.has(trimmed.toLowerCase())) {
      seen.add(trimmed.toLowerCase());
      result.push(trimmed);
    }
  }
  return result;
}

export function toCreatePayload(values: TicketFormValues): CreateTicketPayload {
  return {
    customer_id: values.customer_id.trim(),
    customer_email: values.customer_email.trim(),
    customer_name: values.customer_name.trim(),
    subject: values.subject.trim(),
    description: values.description.trim(),
    category: values.category as CreateTicketPayload['category'],
    priority: values.priority as CreateTicketPayload['priority'],
    status: values.status as CreateTicketPayload['status'],
    assigned_to: values.assigned_to.trim() || null,
    tags: parseTags(values.tagsText),
    metadata: {
      source: values.source as NonNullable<CreateTicketPayload['metadata']>['source'],
      browser: values.browser.trim() || 'Unknown',
      device_type: values.device_type as NonNullable<CreateTicketPayload['metadata']>['device_type'],
    },
    auto_classify: values.auto_classify,
  };
}

export function isSupportedImportFile(fileName: string): boolean {
  const lower = fileName.toLowerCase();
  return lower.endsWith('.csv') || lower.endsWith('.json') || lower.endsWith('.xml');
}

export async function computeUploadIdempotencyKey(file: File, autoClassify: boolean): Promise<string> {
  const arrayBuffer = typeof file.arrayBuffer === 'function'
    ? await file.arrayBuffer()
    : await new Promise<ArrayBuffer>((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(reader.result as ArrayBuffer);
      reader.onerror = () => reject(reader.error ?? new Error('Could not read upload file.'));
      reader.onabort = () => reject(new Error('Upload file read was interrupted.'));
      reader.readAsArrayBuffer(file);
    });
  const suffix = new TextEncoder().encode(`:${file.name}:${file.size}:${autoClassify}`);
  const combined = new Uint8Array(arrayBuffer.byteLength + suffix.byteLength);
  combined.set(new Uint8Array(arrayBuffer), 0);
  combined.set(suffix, arrayBuffer.byteLength);

  if (globalThis.crypto?.subtle?.digest) {
    const hashBuffer = await globalThis.crypto.subtle.digest('SHA-256', combined);
    return Array.from(new Uint8Array(hashBuffer))
      .map((b) => b.toString(16).padStart(2, '0'))
      .join('');
  }

  // Deterministic FNV-1a 64-bit fallback if WebCrypto subtle is unavailable
  let h1 = 0x811c9dc5;
  let h2 = 0x811c9dc5;
  for (let i = 0; i < combined.length; i++) {
    h1 = Math.imul(h1 ^ combined[i], 0x01000193);
    h2 = Math.imul(h2 ^ combined[combined.length - 1 - i], 0x01000193);
  }
  return `fallback-${(h1 >>> 0).toString(16).padStart(8, '0')}-${(h2 >>> 0).toString(16).padStart(8, '0')}`;
}
