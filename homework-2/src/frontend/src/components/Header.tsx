import { useTickets } from '../context/TicketContext';

interface HeaderProps {
  onNewTicket: () => void;
  onBulkImport: () => void;
}

export function Header({ onNewTicket, onBulkImport }: HeaderProps) {
  const { state } = useTickets();

  const statusPill =
    state.serverStatus === 'online'
      ? { label: 'API Online', cls: 'bg-[#DCFFF1] text-[#216E4E] border-[#BAF3DB]', dot: 'bg-[#1F845A]' }
      : state.serverStatus === 'offline'
        ? { label: 'Offline', cls: 'bg-[#FFECEB] text-[#AE2E24] border-[#FFD5D2]', dot: 'bg-[#C9372C]' }
        : { label: 'Server Down', cls: 'bg-[#FFF7D6] text-[#7F5F01] border-[#F5CD47]', dot: 'bg-[#CF9F02]' };

  return (
    <header className="sticky top-0 z-30 border-b border-[#DFE1E6] bg-white">
      <div className="mx-auto flex min-h-14 max-w-[1600px] flex-wrap items-center justify-between gap-2 px-4 py-2 sm:px-6">
        <div className="flex min-w-0 items-center gap-2.5">
          <div
            aria-hidden="true"
            className="flex h-8 w-8 shrink-0 items-center justify-center rounded-[4px] bg-[#0C66E4] text-xs font-extrabold tracking-tight text-white"
          >
            SD
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-base font-bold tracking-tight text-[#172B4D] sm:text-lg">
              SupportDesk AI
            </h1>
            <span className="hidden text-xs font-medium text-[#626F86] sm:inline">
              Service Management
            </span>
            <span
              className={`inline-flex items-center gap-1.5 rounded-[3px] border px-2 py-0.5 text-[11px] font-semibold ${statusPill.cls}`}
            >
              <span className={`h-1.5 w-1.5 rounded-full ${statusPill.dot}`} />
              {statusPill.label}
            </span>
          </div>
        </div>

        <div className="flex shrink-0 items-center gap-2">
          <button
            type="button"
            onClick={onBulkImport}
            className="rounded-[3px] border border-[#DFE1E6] bg-[#F1F2F4] px-2.5 py-1.5 text-xs font-medium text-[#172B4D] transition hover:bg-[#DCDFE4] sm:px-3 sm:text-sm"
          >
            Bulk Import
          </button>
          <button
            type="button"
            onClick={onNewTicket}
            className="rounded-[3px] bg-[#0C66E4] px-3 py-1.5 text-xs font-semibold text-white transition hover:bg-[#0055CC] sm:px-3.5 sm:text-sm"
          >
            + New Ticket
          </button>
        </div>
      </div>
    </header>
  );
}
