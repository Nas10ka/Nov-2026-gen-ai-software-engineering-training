import { STATUSES, type Ticket, type TicketStatus } from '../types/ticket';
import {
  AssigneeAvatar,
  CategoryBadge,
  PriorityBadge,
  StatusBadge,
  formatIssueKey,
} from './ClassificationBadge';

interface TicketDetailDrawerProps {
  ticket: Ticket | null;
  onClose: () => void;
  onEdit: (ticket: Ticket) => void;
  onAutoClassify: (ticket: Ticket) => Promise<void>;
  onStatusChange?: (ticket: Ticket, status: TicketStatus) => Promise<void>;
  classifying: boolean;
}

export function TicketDetailDrawer({
  ticket,
  onClose,
  onEdit,
  onAutoClassify,
  onStatusChange,
  classifying,
}: TicketDetailDrawerProps) {
  if (!ticket) {
    return null;
  }

  const confidencePct =
    ticket.classification_confidence !== null
      ? Math.round(ticket.classification_confidence * 100)
      : null;

  return (
    <div
      role="dialog"
      aria-label="Ticket Details"
      className="fixed inset-0 z-40 flex justify-end bg-[#091E42]/50 backdrop-blur-[1px]"
    >
      <div className="flex h-full w-full max-w-3xl flex-col overflow-y-auto bg-white shadow-2xl">
        {/* Jira Breadcrumb Header */}
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#DFE1E6] px-6 py-3.5">
          <div className="flex items-center gap-2 text-xs text-[#626F86]">
            <span className="rounded-[3px] bg-[#0052CC] px-1.5 py-0.5 font-bold text-white">
              SUP
            </span>
            <span>/</span>
            <span className="font-mono font-semibold text-[#172B4D]">
              {formatIssueKey(ticket.id)}
            </span>
            <span className="hidden font-mono text-[11px] text-[#626F86] sm:inline">
              ({ticket.id})
            </span>
          </div>
          <div className="flex items-center gap-2">
            {onStatusChange && (
              <select
                aria-label="Transition issue status"
                value={ticket.status}
                onChange={(e) => void onStatusChange(ticket, e.target.value as TicketStatus)}
                className="rounded-[3px] border border-[#DFE1E6] bg-[#F1F2F4] px-2.5 py-1 text-xs font-bold text-[#172B4D]"
              >
                {STATUSES.map((s) => (
                  <option key={s.value} value={s.value}>
                    {s.label}
                  </option>
                ))}
              </select>
            )}
            <button
              type="button"
              onClick={() => onEdit(ticket)}
              className="rounded-[3px] border border-[#DFE1E6] bg-[#F1F2F4] px-3 py-1 text-xs font-semibold text-[#172B4D] hover:bg-[#DCDFE4]"
            >
              Edit Ticket
            </button>
            <button
              type="button"
              onClick={onClose}
              aria-label="Close detail panel"
              className="rounded-[3px] p-1.5 text-[#44546F] hover:bg-[#EBECF0]"
            >
              ✕
            </button>
          </div>
        </div>

        {/* Two-column Jira Issue Body */}
        <div className="grid flex-1 grid-cols-1 gap-6 p-6 md:grid-cols-5">
          {/* Main Left Pane */}
          <div className="space-y-5 md:col-span-3">
            <div>
              <h2 className="text-xl font-bold text-[#172B4D]">{ticket.subject}</h2>
              <div className="mt-2.5 flex flex-wrap items-center gap-2">
                <StatusBadge status={ticket.status} />
                <CategoryBadge category={ticket.category} />
                <PriorityBadge priority={ticket.priority} />
                {ticket.classification_overridden && (
                  <span className="rounded-[3px] bg-[#FFF7D6] px-2 py-0.5 text-[11px] font-bold text-[#7F5F01]">
                    Manual Override
                  </span>
                )}
              </div>
            </div>

            <div>
              <h3 className="text-xs font-bold tracking-wider text-[#626F86] uppercase">
                Description
              </h3>
              <p className="mt-2 whitespace-pre-wrap rounded-[4px] border border-[#DFE1E6] bg-[#F7F8F9] p-3.5 text-sm leading-relaxed text-[#172B4D]">
                {ticket.description}
              </p>
            </div>

            {/* Auto-Classification Panel */}
            <section className="rounded-[4px] border border-[#CCE0FF] bg-[#E9F2FF]/50 p-4">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h3 className="text-sm font-bold text-[#09326C]">
                  Auto-Classification Analysis
                </h3>
                <button
                  type="button"
                  disabled={classifying}
                  onClick={() => void onAutoClassify(ticket)}
                  className="rounded-[3px] bg-[#0C66E4] px-3 py-1.5 text-xs font-semibold text-white transition hover:bg-[#0055CC] disabled:opacity-50"
                >
                  {classifying ? 'Classifying...' : 'Run Auto-Classify'}
                </button>
              </div>

              {confidencePct !== null ? (
                <div className="mt-3 space-y-3 text-sm">
                  <div>
                    <div className="flex justify-between text-xs font-semibold text-[#09326C]">
                      <span>Confidence Score</span>
                      <span>{confidencePct}%</span>
                    </div>
                    <div className="mt-1 h-2 w-full overflow-hidden rounded-full bg-[#CCE0FF]">
                      <div
                        className="h-full rounded-full bg-[#0C66E4] transition-all"
                        style={{ width: `${confidencePct}%` }}
                      />
                    </div>
                  </div>
                  {ticket.classification_reasoning && (
                    <p className="text-xs leading-relaxed text-[#172B4D]">
                      <strong className="font-semibold">Reasoning: </strong>
                      {ticket.classification_reasoning}
                    </p>
                  )}
                  {ticket.classification_keywords.length > 0 && (
                    <div className="flex flex-wrap items-center gap-1.5">
                      <span className="text-xs font-semibold text-[#172B4D]">Keywords:</span>
                      {ticket.classification_keywords.map((kw) => (
                        <span
                          key={kw}
                          className="rounded-[3px] border border-[#CCE0FF] bg-white px-2 py-0.5 text-xs font-medium text-[#0055CC]"
                        >
                          {kw}
                        </span>
                      ))}
                    </div>
                  )}
                </div>
              ) : (
                <p className="mt-2 text-xs text-[#09326C]/80">
                  Not yet classified. Click &ldquo;Run Auto-Classify&rdquo; to compute category, priority, and confidence.
                </p>
              )}
            </section>
          </div>

          {/* Right Details Sidebar */}
          <aside className="space-y-4 md:col-span-2">
            <div className="rounded-[4px] border border-[#DFE1E6] bg-[#F7F8F9] p-4">
              <h3 className="mb-3 border-b border-[#DFE1E6] pb-2 text-xs font-bold tracking-wider text-[#44546F] uppercase">
                Details
              </h3>
              <dl className="space-y-3 text-xs">
                <div>
                  <dt className="font-semibold text-[#626F86]">Assignee</dt>
                  <dd className="mt-1">
                    <AssigneeAvatar name={ticket.assigned_to} />
                  </dd>
                </div>
                <div>
                  <dt className="font-semibold text-[#626F86]">Reporter</dt>
                  <dd className="mt-0.5 font-medium text-[#172B4D]">{ticket.customer_name}</dd>
                  <dd className="text-[#44546F]">{ticket.customer_email}</dd>
                  <dd className="font-mono text-[11px] text-[#626F86]">{ticket.customer_id}</dd>
                </div>
                <div>
                  <dt className="font-semibold text-[#626F86]">Source &amp; Environment</dt>
                  <dd className="mt-0.5 text-[#172B4D]">
                    {ticket.metadata.source} &middot; {ticket.metadata.device_type} (
                    {ticket.metadata.browser})
                  </dd>
                </div>
                {ticket.tags.length > 0 && (
                  <div>
                    <dt className="font-semibold text-[#626F86]">Labels</dt>
                    <dd className="mt-1 flex flex-wrap gap-1">
                      {ticket.tags.map((tag) => (
                        <span
                          key={tag}
                          className="rounded-[3px] border border-[#DFE1E6] bg-white px-2 py-0.5 text-[11px] font-medium text-[#44546F]"
                        >
                          #{tag}
                        </span>
                      ))}
                    </dd>
                  </div>
                )}
                <div className="border-t border-[#DFE1E6] pt-2.5">
                  <dt className="font-semibold text-[#626F86]">Created</dt>
                  <dd className="mt-0.5 text-[#172B4D]">
                    {new Date(ticket.created_at).toLocaleString()}
                  </dd>
                </div>
                <div>
                  <dt className="font-semibold text-[#626F86]">Updated</dt>
                  <dd className="mt-0.5 text-[#172B4D]">
                    {new Date(ticket.updated_at).toLocaleString()}
                  </dd>
                </div>
                <div>
                  <dt className="font-semibold text-[#626F86]">Resolved</dt>
                  <dd className="mt-0.5 text-[#172B4D]">
                    {ticket.resolved_at ? new Date(ticket.resolved_at).toLocaleString() : 'Not resolved'}
                  </dd>
                </div>
              </dl>
            </div>
          </aside>
        </div>

        <div className="flex justify-end gap-2 border-t border-[#DFE1E6] px-6 py-3.5">
          <button
            type="button"
            onClick={onClose}
            className="rounded-[3px] border border-[#DFE1E6] bg-white px-4 py-1.5 text-sm font-medium text-[#172B4D] hover:bg-[#F1F2F4]"
          >
            Close
          </button>
        </div>
      </div>
    </div>
  );
}
