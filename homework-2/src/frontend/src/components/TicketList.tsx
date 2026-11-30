import { useTickets } from '../context/TicketContext';
import type { Ticket } from '../types/ticket';
import {
  AssigneeAvatar,
  CategoryBadge,
  PriorityBadge,
  StatusBadge,
  formatIssueKey,
} from './ClassificationBadge';

interface TicketListProps {
  onEdit: (ticket: Ticket) => void;
  onDelete: (ticket: Ticket) => void;
  onAutoClassify: (ticket: Ticket) => Promise<void>;
  classifyingId: string | null;
}

export function TicketList({ onEdit, onDelete, onAutoClassify, classifyingId }: TicketListProps) {
  const { state, selectTicket } = useTickets();
  const { tickets, loading, selectedTicket } = state;

  if (loading && tickets.length === 0) {
    return (
      <div className="rounded-[4px] border border-[#DFE1E6] bg-white p-10 text-center text-sm text-[#626F86]">
        Loading tickets...
      </div>
    );
  }

  if (tickets.length === 0) {
    return (
      <div className="rounded-[4px] border border-dashed border-[#C1C7D0] bg-white p-10 text-center">
        <p className="text-base font-semibold text-[#172B4D]">No tickets match your current queue.</p>
        <p className="mt-1 text-sm text-[#626F86]">
          Create a new ticket, switch queues, or use Bulk Import (CSV / JSON / XML).
        </p>
      </div>
    );
  }

  return (
    <div className="overflow-hidden rounded-[4px] border border-[#DFE1E6] bg-white">
      {/* Desktop Issue Navigator Table */}
      <div className="hidden overflow-x-auto md:block">
        <table className="min-w-full divide-y divide-[#DFE1E6] text-left text-sm">
          <thead className="bg-[#F7F8F9] text-[11px] font-bold tracking-wider text-[#626F86] uppercase">
            <tr>
              <th className="px-2.5 py-2.5">Key</th>
              <th className="px-2.5 py-2.5">Summary &amp; Reporter</th>
              <th className="px-2.5 py-2.5">Category</th>
              <th className="px-2.5 py-2.5">Priority</th>
              <th className="px-2.5 py-2.5">Status</th>
              <th className="px-2.5 py-2.5">Assignee</th>
              <th className="px-2.5 py-2.5 whitespace-nowrap">AI Score</th>
              <th className="px-2.5 py-2.5 text-right">Actions</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[#F1F2F4]">
            {tickets.map((ticket) => {
              const isSelected = selectedTicket?.id === ticket.id;
              return (
                <tr
                  key={ticket.id}
                  className={`transition hover:bg-[#F7F8F9] ${isSelected ? 'bg-[#E9F2FF]/60' : ''}`}
                >
                  <td className="px-2.5 py-2.5 whitespace-nowrap">
                    <button
                      type="button"
                      onClick={() => selectTicket(ticket)}
                      className="font-mono text-xs font-semibold text-[#0C66E4] hover:underline"
                    >
                      {formatIssueKey(ticket.id)}
                    </button>
                  </td>
                  <td className="max-w-[230px] px-2.5 py-2.5">
                    <button
                      type="button"
                      onClick={() => selectTicket(ticket)}
                      className="block w-full truncate text-left font-medium text-[#172B4D] hover:text-[#0C66E4]"
                    >
                      {ticket.subject}
                    </button>
                    <div className="mt-0.5 truncate text-xs text-[#626F86]">
                      {ticket.customer_name} &middot; {ticket.customer_email}
                    </div>
                  </td>
                  <td className="px-2.5 py-2.5 whitespace-nowrap">
                    <CategoryBadge category={ticket.category} />
                  </td>
                  <td className="px-2.5 py-2.5 whitespace-nowrap">
                    <PriorityBadge priority={ticket.priority} />
                  </td>
                  <td className="px-2.5 py-2.5 whitespace-nowrap">
                    <StatusBadge status={ticket.status} />
                  </td>
                  <td className="px-2.5 py-2.5 whitespace-nowrap">
                    <AssigneeAvatar name={ticket.assigned_to} />
                  </td>
                  <td className="px-2.5 py-2.5 whitespace-nowrap text-xs text-[#44546F]">
                    {ticket.classification_confidence !== null ? (
                      <span className="inline-flex items-center gap-1 font-semibold">
                        {Math.round(ticket.classification_confidence * 100)}%
                        {ticket.classification_overridden && (
                          <span className="rounded-[3px] bg-[#FFF7D6] px-1.5 py-0.5 text-[10px] font-bold text-[#7F5F01]">
                            Override
                          </span>
                        )}
                      </span>
                    ) : (
                      <span className="text-[#626F86]">Unclassified</span>
                    )}
                  </td>
                  <td className="px-2.5 py-2.5 text-right whitespace-nowrap">
                    <div className="inline-flex items-center gap-1">
                      <button
                        type="button"
                        onClick={() => selectTicket(ticket)}
                        className="rounded-[3px] px-2 py-1 text-xs font-medium text-[#44546F] hover:bg-[#EBECF0]"
                      >
                        View
                      </button>
                      <button
                        type="button"
                        disabled={classifyingId === ticket.id}
                        onClick={() => void onAutoClassify(ticket)}
                        className="rounded-[3px] bg-[#E9F2FF] px-2 py-1 text-xs font-semibold text-[#0055CC] hover:bg-[#CCE0FF] disabled:opacity-50"
                      >
                        {classifyingId === ticket.id ? 'Classifying...' : 'Classify'}
                      </button>
                      <button
                        type="button"
                        onClick={() => onEdit(ticket)}
                        className="rounded-[3px] px-2 py-1 text-xs font-medium text-[#44546F] hover:bg-[#EBECF0]"
                      >
                        Edit
                      </button>
                      <button
                        type="button"
                        onClick={() => onDelete(ticket)}
                        className="rounded-[3px] px-2 py-1 text-xs font-medium text-[#C9372C] hover:bg-[#FFECEB]"
                      >
                        Delete
                      </button>
                    </div>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      {/* Mobile Cards */}
      <div className="divide-y divide-[#DFE1E6] md:hidden">
        {tickets.map((ticket) => (
          <div key={ticket.id} className="space-y-2.5 p-4">
            <div className="flex items-start justify-between gap-2">
              <div>
                <span className="font-mono text-[11px] font-semibold text-[#0C66E4]">
                  {formatIssueKey(ticket.id)}
                </span>
                <button
                  type="button"
                  onClick={() => selectTicket(ticket)}
                  className="mt-0.5 block text-left text-sm font-semibold text-[#172B4D] hover:text-[#0C66E4]"
                >
                  {ticket.subject}
                </button>
              </div>
              <PriorityBadge priority={ticket.priority} />
            </div>
            <p className="break-words text-xs text-[#626F86]">
              {ticket.customer_name} &middot; {ticket.customer_email}
            </p>
            <div className="flex flex-wrap items-center gap-2">
              <CategoryBadge category={ticket.category} />
              <StatusBadge status={ticket.status} />
            </div>
            <div className="flex flex-wrap gap-2 pt-1">
              <button
                type="button"
                onClick={() => selectTicket(ticket)}
                className="rounded-[3px] border border-[#DFE1E6] px-2.5 py-1 text-xs font-medium text-[#44546F]"
              >
                View
              </button>
              <button
                type="button"
                disabled={classifyingId === ticket.id}
                onClick={() => void onAutoClassify(ticket)}
                className="rounded-[3px] bg-[#E9F2FF] px-2.5 py-1 text-xs font-semibold text-[#0055CC] disabled:opacity-50"
              >
                {classifyingId === ticket.id ? 'Classifying...' : 'Classify'}
              </button>
              <button
                type="button"
                onClick={() => onEdit(ticket)}
                className="rounded-[3px] border border-[#DFE1E6] px-2.5 py-1 text-xs font-medium text-[#44546F]"
              >
                Edit
              </button>
              <button
                type="button"
                onClick={() => onDelete(ticket)}
                className="rounded-[3px] border border-[#FFD5D2] px-2.5 py-1 text-xs font-medium text-[#C9372C]"
              >
                Delete
              </button>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
