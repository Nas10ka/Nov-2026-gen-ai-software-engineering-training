import { useEffect, useState, type FormEvent } from 'react';
import { ApiError } from '../api/ticketsApi';
import {
  CATEGORIES,
  DEVICE_TYPES,
  PRIORITIES,
  SOURCES,
  STATUSES,
  type Ticket,
} from '../types/ticket';
import {
  parseTags,
  toCreatePayload,
  validateTicketForm,
  type TicketFormValues,
  type ValidationErrors,
} from '../utils/validation';
import { useTickets } from '../context/TicketContext';

interface TicketFormModalProps {
  isOpen: boolean;
  editingTicket: Ticket | null;
  onClose: () => void;
}

function buildInitialValues(ticket: Ticket | null): TicketFormValues {
  if (ticket) {
    return {
      customer_id: ticket.customer_id,
      customer_email: ticket.customer_email,
      customer_name: ticket.customer_name,
      subject: ticket.subject,
      description: ticket.description,
      category: ticket.category,
      priority: ticket.priority,
      status: ticket.status,
      assigned_to: ticket.assigned_to ?? '',
      tagsText: ticket.tags.join(', '),
      source: ticket.metadata.source,
      browser: ticket.metadata.browser,
      device_type: ticket.metadata.device_type,
      auto_classify: false,
    };
  }
  return {
    customer_id: '',
    customer_email: '',
    customer_name: '',
    subject: '',
    description: '',
    category: 'other',
    priority: 'medium',
    status: 'new',
    assigned_to: '',
    tagsText: '',
    source: 'web_form',
    browser: 'Chrome 130',
    device_type: 'desktop',
    auto_classify: true,
  };
}

export function TicketFormModal({ isOpen, editingTicket, onClose }: TicketFormModalProps) {
  const { createTicket, updateTicket } = useTickets();
  const [values, setValues] = useState<TicketFormValues>(() => buildInitialValues(editingTicket));
  const [errors, setErrors] = useState<ValidationErrors>({});
  const [submitError, setSubmitError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  useEffect(() => {
    if (isOpen) {
      setValues(buildInitialValues(editingTicket));
      setErrors({});
      setSubmitError(null);
    }
  }, [isOpen, editingTicket]);

  if (!isOpen) {
    return null;
  }

  const updateField = <K extends keyof TicketFormValues>(field: K, value: TicketFormValues[K]) => {
    setValues((prev) => ({ ...prev, [field]: value }));
    if (errors[field]) {
      setErrors((prev) => ({ ...prev, [field]: undefined }));
    }
  };

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setSubmitError(null);

    const validationErrors = validateTicketForm(values);
    if (Object.keys(validationErrors).length > 0) {
      setErrors(validationErrors);
      return;
    }

    setSubmitting(true);
    try {
      if (editingTicket) {
        await updateTicket(editingTicket.id, {
          customer_id: values.customer_id.trim(),
          customer_email: values.customer_email.trim(),
          customer_name: values.customer_name.trim(),
          subject: values.subject.trim(),
          description: values.description.trim(),
          category: values.category as Ticket['category'],
          priority: values.priority as Ticket['priority'],
          status: values.status as Ticket['status'],
          assigned_to: values.assigned_to.trim() || null,
          clear_assigned_to: !values.assigned_to.trim(),
          tags: parseTags(values.tagsText),
          metadata: {
            source: values.source as Ticket['metadata']['source'],
            browser: values.browser.trim() || 'Unknown',
            device_type: values.device_type as Ticket['metadata']['device_type'],
          },
        });
      } else {
        await createTicket(toCreatePayload(values));
      }
      onClose();
    } catch (err) {
      if (err instanceof ApiError) {
        setSubmitError(err.message);
        if (err.details) {
          const mapped: ValidationErrors = {};
          for (const [key, msgs] of Object.entries(err.details)) {
            if (msgs.length > 0) {
              mapped[key as keyof TicketFormValues] = msgs[0];
            }
          }
          setErrors((prev) => ({ ...prev, ...mapped }));
        }
      } else {
        setSubmitError('Failed to save ticket. Your inputs are preserved.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label={editingTicket ? 'Edit Ticket' : 'Create New Ticket'}
      className="fixed inset-0 z-50 flex items-center justify-center bg-[#091E42]/50 p-4"
    >
      <div className="max-h-[90vh] w-full max-w-2xl overflow-y-auto rounded-[4px] border border-[#DFE1E6] bg-white shadow-2xl">
        <div className="flex items-center justify-between border-b border-[#DFE1E6] px-6 py-4">
          <h2 className="text-lg font-bold text-[#172B4D]">
            {editingTicket ? 'Edit Support Ticket' : 'Create Support Ticket'}
          </h2>
          <button
            type="button"
            onClick={onClose}
            aria-label="Close form modal"
            className="rounded-[3px] p-1.5 text-[#44546F] hover:bg-[#EBECF0]"
          >
            ✕
          </button>
        </div>

        <form onSubmit={(e) => void handleSubmit(e)} noValidate className="space-y-4 p-6">
          {submitError && (
            <div
              role="alert"
              className="rounded-[4px] border border-[#FFD5D2] bg-[#FFECEB] px-3.5 py-2.5 text-sm text-[#AE2E24]"
            >
              {submitError}
            </div>
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label htmlFor="ticket-customer-id" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Customer ID *
              </label>
              <input
                id="ticket-customer-id"
                type="text"
                value={values.customer_id}
                onChange={(e) => updateField('customer_id', e.target.value)}
                placeholder="CUST-101"
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
              />
              {errors.customer_id && (
                <p className="mt-1 text-xs text-[#C9372C]">{errors.customer_id}</p>
              )}
            </div>

            <div>
              <label htmlFor="ticket-customer-name" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Customer Name *
              </label>
              <input
                id="ticket-customer-name"
                type="text"
                value={values.customer_name}
                onChange={(e) => updateField('customer_name', e.target.value)}
                placeholder="Jane Doe"
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
              />
              {errors.customer_name && (
                <p className="mt-1 text-xs text-[#C9372C]">{errors.customer_name}</p>
              )}
            </div>

            <div>
              <label htmlFor="ticket-customer-email" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Customer Email *
              </label>
              <input
                id="ticket-customer-email"
                type="email"
                value={values.customer_email}
                onChange={(e) => updateField('customer_email', e.target.value)}
                placeholder="jane@example.com"
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
              />
              {errors.customer_email && (
                <p className="mt-1 text-xs text-[#C9372C]">{errors.customer_email}</p>
              )}
            </div>
          </div>

          <div>
            <div className="mb-1 flex justify-between text-xs">
              <label htmlFor="ticket-subject" className="font-semibold text-[#44546F]">
                Subject *
              </label>
              <span className="text-[#626F86]">{values.subject.trim().length} / 200</span>
            </div>
            <input
              id="ticket-subject"
              type="text"
              value={values.subject}
              onChange={(e) => updateField('subject', e.target.value)}
              placeholder="Brief summary of the issue"
              className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
            />
            {errors.subject && <p className="mt-1 text-xs text-[#C9372C]">{errors.subject}</p>}
          </div>

          <div>
            <div className="mb-1 flex justify-between text-xs">
              <label htmlFor="ticket-description" className="font-semibold text-[#44546F]">
                Description * (10–2000 chars)
              </label>
              <span className="text-[#626F86]">{values.description.trim().length} / 2000</span>
            </div>
            <textarea
              id="ticket-description"
              rows={4}
              value={values.description}
              onChange={(e) => updateField('description', e.target.value)}
              placeholder="Describe the customer issue, error messages, or reproduction steps..."
              className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-2 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
            />
            {errors.description && (
              <p className="mt-1 text-xs text-[#C9372C]">{errors.description}</p>
            )}
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label htmlFor="ticket-category" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Category
              </label>
              <select
                id="ticket-category"
                value={values.category}
                onChange={(e) => updateField('category', e.target.value)}
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              >
                {CATEGORIES.map((c) => (
                  <option key={c.value} value={c.value}>
                    {c.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="ticket-priority" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Priority
              </label>
              <select
                id="ticket-priority"
                value={values.priority}
                onChange={(e) => updateField('priority', e.target.value)}
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              >
                {PRIORITIES.map((p) => (
                  <option key={p.value} value={p.value}>
                    {p.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="ticket-status" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Status
              </label>
              <select
                id="ticket-status"
                value={values.status}
                onChange={(e) => updateField('status', e.target.value)}
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              >
                {STATUSES.map((s) => (
                  <option key={s.value} value={s.value}>
                    {s.label}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label htmlFor="ticket-assigned" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Assigned Agent
              </label>
              <input
                id="ticket-assigned"
                type="text"
                value={values.assigned_to}
                onChange={(e) => updateField('assigned_to', e.target.value)}
                placeholder="agent_sam"
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              />
            </div>

            <div>
              <label htmlFor="ticket-tags" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Tags (comma or semicolon separated)
              </label>
              <input
                id="ticket-tags"
                type="text"
                value={values.tagsText}
                onChange={(e) => updateField('tagsText', e.target.value)}
                placeholder="login, 2fa, urgent"
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              />
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label htmlFor="ticket-source" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Source
              </label>
              <select
                id="ticket-source"
                value={values.source}
                onChange={(e) => updateField('source', e.target.value)}
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              >
                {SOURCES.map((s) => (
                  <option key={s.value} value={s.value}>
                    {s.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="ticket-device" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Device Type
              </label>
              <select
                id="ticket-device"
                value={values.device_type}
                onChange={(e) => updateField('device_type', e.target.value)}
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              >
                {DEVICE_TYPES.map((d) => (
                  <option key={d.value} value={d.value}>
                    {d.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label htmlFor="ticket-browser" className="mb-1 block text-xs font-semibold text-[#44546F]">
                Browser
              </label>
              <input
                id="ticket-browser"
                type="text"
                value={values.browser}
                onChange={(e) => updateField('browser', e.target.value)}
                className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D]"
              />
            </div>
          </div>

          {!editingTicket && (
            <label className="flex items-center gap-2 rounded-[4px] border border-[#CCE0FF] bg-[#E9F2FF]/60 px-3 py-2 text-sm text-[#09326C]">
              <input
                type="checkbox"
                checked={values.auto_classify}
                onChange={(e) => updateField('auto_classify', e.target.checked)}
                className="h-4 w-4 rounded border-[#DFE1E6] text-[#0C66E4]"
              />
              <span>Run auto-classification on create (category, priority &amp; confidence)</span>
            </label>
          )}

          <div className="flex justify-end gap-2 border-t border-[#DFE1E6] pt-4">
            <button
              type="button"
              onClick={onClose}
              className="rounded-[3px] border border-[#DFE1E6] bg-white px-4 py-1.5 text-sm font-medium text-[#172B4D] hover:bg-[#F1F2F4]"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={submitting}
              className="rounded-[3px] bg-[#0C66E4] px-5 py-1.5 text-sm font-semibold text-white hover:bg-[#0055CC] disabled:opacity-50"
            >
              {submitting ? 'Saving...' : editingTicket ? 'Save Changes' : 'Create Ticket'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
