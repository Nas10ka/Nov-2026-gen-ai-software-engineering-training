import { useTickets } from '../context/TicketContext';
import type { TicketFilters } from '../types/ticket';

export type ViewMode = 'list' | 'board';

interface JiraSidebarProps {
  viewMode: ViewMode;
  onChangeViewMode: (mode: ViewMode) => void;
}

interface QueuePreset {
  id: string;
  label: string;
  filters: Partial<TicketFilters>;
}

const QUEUE_PRESETS: QueuePreset[] = [
  { id: 'all', label: 'All open & closed', filters: { category: '', priority: '', status: '' } },
  { id: 'new', label: 'New triage', filters: { category: '', priority: '', status: 'new' } },
  { id: 'in_progress', label: 'In progress', filters: { category: '', priority: '', status: 'in_progress' } },
  { id: 'waiting', label: 'Waiting on customer', filters: { category: '', priority: '', status: 'waiting_customer' } },
  { id: 'urgent', label: 'Urgent priority', filters: { category: '', priority: 'urgent', status: '' } },
  { id: 'resolved', label: 'Resolved', filters: { category: '', priority: '', status: 'resolved' } },
];

export function JiraSidebar({ viewMode, onChangeViewMode }: JiraSidebarProps) {
  const { state, setFilters } = useTickets();
  const { filters } = state;

  const isPresetActive = (preset: QueuePreset) =>
    filters.category === (preset.filters.category ?? '') &&
    filters.priority === (preset.filters.priority ?? '') &&
    filters.status === (preset.filters.status ?? '');

  return (
    <aside
      aria-label="Service project navigation"
      className="w-full shrink-0 border-b border-[#DFE1E6] bg-[#F7F8F9] lg:w-52 lg:border-r lg:border-b-0"
    >
      <div className="p-4">
        {/* Project Header */}
        <div className="mb-5 flex items-center gap-2.5 rounded-[4px] px-2 py-1.5">
          <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-[4px] bg-[#0052CC] text-xs font-bold text-white">
            SUP
          </div>
          <div className="min-w-0">
            <p className="truncate text-sm font-bold text-[#172B4D]">Customer Support</p>
            <p className="truncate text-[11px] text-[#626F86]">Service project</p>
          </div>
        </div>

        {/* View Switcher */}
        <div className="mb-5">
          <p className="mb-1.5 px-2 text-[11px] font-bold tracking-wider text-[#626F86] uppercase">
            Views
          </p>
          <div className="grid grid-cols-2 gap-1 lg:grid-cols-1">
            <button
              type="button"
              onClick={() => onChangeViewMode('list')}
              aria-pressed={viewMode === 'list'}
              className={`flex items-center gap-2 rounded-[3px] px-2.5 py-1.5 text-left text-sm font-medium transition ${
                viewMode === 'list'
                  ? 'bg-[#E9F2FF] font-semibold text-[#0C66E4]'
                  : 'text-[#44546F] hover:bg-[#EBECF0]'
              }`}
            >
              <span aria-hidden="true">☰</span>
              <span>List view</span>
            </button>
            <button
              type="button"
              onClick={() => onChangeViewMode('board')}
              aria-pressed={viewMode === 'board'}
              className={`flex items-center gap-2 rounded-[3px] px-2.5 py-1.5 text-left text-sm font-medium transition ${
                viewMode === 'board'
                  ? 'bg-[#E9F2FF] font-semibold text-[#0C66E4]'
                  : 'text-[#44546F] hover:bg-[#EBECF0]'
              }`}
            >
              <span aria-hidden="true">⊞</span>
              <span>Board view</span>
            </button>
          </div>
        </div>

        {/* Queues */}
        <div>
          <p className="mb-1.5 px-2 text-[11px] font-bold tracking-wider text-[#626F86] uppercase">
            Queues
          </p>
          <nav aria-label="Ticket queues" className="flex flex-wrap gap-1 lg:flex-col">
            {QUEUE_PRESETS.map((preset) => {
              const active = isPresetActive(preset);
              return (
                <button
                  key={preset.id}
                  type="button"
                  onClick={() =>
                    setFilters({
                      category: preset.filters.category ?? '',
                      priority: preset.filters.priority ?? '',
                      status: preset.filters.status ?? '',
                      search: filters.search,
                    })
                  }
                  className={`flex items-center justify-between rounded-[3px] px-2.5 py-1.5 text-left text-sm transition ${
                    active
                      ? 'bg-[#E9F2FF] font-semibold text-[#0C66E4]'
                      : 'text-[#44546F] hover:bg-[#EBECF0]'
                  }`}
                >
                  <span>{preset.label}</span>
                </button>
              );
            })}
          </nav>
        </div>
      </div>
    </aside>
  );
}
