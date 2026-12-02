import { useTickets } from '../context/TicketContext';
import { STATUSES, type Ticket, type TicketStatus } from '../types/ticket';
import { AssigneeAvatar, CategoryBadge, PriorityBadge, formatIssueKey } from './ClassificationBadge';

interface TicketBoardProps {
  onStatusChange: (ticket: Ticket, status: TicketStatus) => Promise<void>;
}

export function TicketBoard({ onStatusChange }: TicketBoardProps) {
  const { state, selectTicket } = useTickets();
  const { tickets, loading } = state;

  if (loading && tickets.length === 0) {
    return (
      <div className="rounded-[4px] border border-[#DFE1E6] bg-white p-10 text-center text-sm text-[#626F86]">
        Loading board issues...
      </div>
    );
  }

  return (
    <div
      data-testid="jira-board"
      className="grid grid-cols-1 gap-3 md:grid-cols-2 xl:grid-cols-5"
    >
      {STATUSES.map((col) => {
        const columnTickets = tickets.filter((t) => t.status === col.value);
        return (
          <section
            key={col.value}
            aria-label={`${col.label} column`}
            onDragOver={(e) => e.preventDefault()}
            onDrop={(e) => {
              e.preventDefault();
              const ticketId = e.dataTransfer.getData('text/plain');
              const dragged = tickets.find((t) => t.id === ticketId);
              if (dragged && dragged.status !== col.value) {
                void onStatusChange(dragged, col.value);
              }
            }}
            className="flex min-h-[280px] flex-col rounded-[4px] border border-[#DFE1E6] bg-[#F1F2F4] p-2.5"
          >
            <div className="mb-2.5 flex items-center justify-between px-1">
              <h3 className="text-[11px] font-bold tracking-wider text-[#44546F] uppercase">
                {col.label}
              </h3>
              <span className="rounded-full bg-[#DFE1E6] px-2 py-0.5 text-[11px] font-bold text-[#172B4D]">
                {columnTickets.length}
              </span>
            </div>

            <div className="flex-1 space-y-2">
              {columnTickets.length === 0 ? (
                <p className="rounded-[3px] border border-dashed border-[#DFE1E6] bg-white/50 p-3 text-center text-xs text-[#626F86]">
                  No tickets
                </p>
              ) : (
                columnTickets.map((ticket) => (
                  <article
                    key={ticket.id}
                    draggable
                    onDragStart={(e) => e.dataTransfer.setData('text/plain', ticket.id)}
                    className="rounded-[4px] border border-[#DFE1E6] bg-white p-3 shadow-2xs transition hover:border-[#0C66E4] hover:bg-[#F7F8F9]"
                  >
                    <button
                      type="button"
                      onClick={() => selectTicket(ticket)}
                      className="block w-full text-left text-sm font-medium text-[#172B4D] hover:text-[#0C66E4]"
                    >
                      {ticket.subject}
                    </button>

                    <div className="mt-2 flex flex-wrap items-center gap-1.5">
                      <CategoryBadge category={ticket.category} />
                      {ticket.classification_confidence !== null && (
                        <span className="rounded-[3px] bg-[#E9F2FF] px-1.5 py-0.5 text-[10px] font-semibold text-[#0055CC]">
                          AI {Math.round(ticket.classification_confidence * 100)}%
                        </span>
                      )}
                    </div>

                    <div className="mt-3 flex items-center justify-between gap-2 border-t border-[#F1F2F4] pt-2">
                      <div className="flex items-center gap-2">
                        <PriorityBadge priority={ticket.priority} />
                        <span className="font-mono text-[11px] font-semibold text-[#626F86]">
                          {formatIssueKey(ticket.id)}
                        </span>
                      </div>
                      <AssigneeAvatar name={ticket.assigned_to} />
                    </div>

                    <div className="mt-2">
                      <select
                        aria-label={`Move ${formatIssueKey(ticket.id)} status`}
                        value={ticket.status}
                        onChange={(e) =>
                          void onStatusChange(ticket, e.target.value as TicketStatus)
                        }
                        className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-2 py-1 text-xs font-medium text-[#172B4D]"
                      >
                        {STATUSES.map((s) => (
                          <option key={s.value} value={s.value}>
                            {s.label}
                          </option>
                        ))}
                      </select>
                    </div>
                  </article>
                ))
              )}
            </div>
          </section>
        );
      })}
    </div>
  );
}
