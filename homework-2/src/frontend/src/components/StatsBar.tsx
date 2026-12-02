import { useTickets } from '../context/TicketContext';

export function StatsBar() {
  const { state } = useTickets();
  const tickets = state.tickets;

  const total = tickets.length;
  const urgent = tickets.filter((t) => t.priority === 'urgent').length;
  const open = tickets.filter(
    (t) => t.status === 'new' || t.status === 'in_progress' || t.status === 'waiting_customer',
  ).length;
  const resolved = tickets.filter((t) => t.status === 'resolved' || t.status === 'closed').length;

  const cards = [
    { label: 'Total Tickets', value: total, tone: 'text-[#172B4D]', accent: 'border-l-[#0C66E4]' },
    { label: 'Urgent Priority', value: urgent, tone: 'text-[#C9372C]', accent: 'border-l-[#C9372C]' },
    { label: 'Active Queue', value: open, tone: 'text-[#0055CC]', accent: 'border-l-[#0055CC]' },
    { label: 'Resolved / Closed', value: resolved, tone: 'text-[#216E4E]', accent: 'border-l-[#1F845A]' },
  ];

  return (
    <section aria-label="Ticket summary metrics" className="grid grid-cols-2 gap-3 lg:grid-cols-4">
      {cards.map((card) => (
        <div
          key={card.label}
          className={`rounded-[4px] border border-[#DFE1E6] border-l-4 bg-white px-4 py-3 ${card.accent}`}
        >
          <p className="text-[11px] font-bold tracking-wider text-[#626F86] uppercase">
            {card.label}
          </p>
          <p className={`mt-1 text-2xl font-bold ${card.tone}`}>{card.value}</p>
        </div>
      ))}
    </section>
  );
}
