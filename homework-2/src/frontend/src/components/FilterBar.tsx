import { useTickets } from '../context/TicketContext';
import {
  CATEGORIES,
  PRIORITIES,
  STATUSES,
  type TicketCategory,
  type TicketPriority,
  type TicketStatus,
} from '../types/ticket';

export function FilterBar() {
  const { state, setFilters, clearFilters } = useTickets();
  const { filters } = state;

  const hasActiveFilters =
    filters.category !== '' || filters.priority !== '' || filters.status !== '' || filters.search !== '';

  return (
    <section
      aria-label="Filter tickets"
      className="rounded-[4px] border border-[#DFE1E6] bg-white p-3.5"
    >
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <div className="lg:col-span-2">
          <label htmlFor="filter-search" className="mb-1 block text-xs font-semibold text-[#44546F]">
            Search
          </label>
          <input
            id="filter-search"
            type="search"
            value={filters.search}
            onChange={(e) => setFilters({ ...filters, search: e.target.value })}
            placeholder="Search issues, customer, tag..."
            className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] placeholder:text-[#626F86] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
          />
        </div>

        <div>
          <label htmlFor="filter-category" className="mb-1 block text-xs font-semibold text-[#44546F]">
            Category
          </label>
          <select
            id="filter-category"
            value={filters.category}
            onChange={(e) =>
              setFilters({ ...filters, category: e.target.value as TicketCategory | '' })
            }
            className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
          >
            <option value="">All Categories</option>
            {CATEGORIES.map((c) => (
              <option key={c.value} value={c.value}>
                {c.label}
              </option>
            ))}
          </select>
        </div>

        <div>
          <label htmlFor="filter-priority" className="mb-1 block text-xs font-semibold text-[#44546F]">
            Priority
          </label>
          <select
            id="filter-priority"
            value={filters.priority}
            onChange={(e) =>
              setFilters({ ...filters, priority: e.target.value as TicketPriority | '' })
            }
            className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
          >
            <option value="">All Priorities</option>
            {PRIORITIES.map((p) => (
              <option key={p.value} value={p.value}>
                {p.label}
              </option>
            ))}
          </select>
        </div>

        <div className="flex flex-col justify-end gap-1">
          <label htmlFor="filter-status" className="block text-xs font-semibold text-[#44546F]">
            Status
          </label>
          <div className="flex gap-2">
            <select
              id="filter-status"
              value={filters.status}
              onChange={(e) =>
                setFilters({ ...filters, status: e.target.value as TicketStatus | '' })
              }
              className="w-full rounded-[3px] border border-[#DFE1E6] bg-[#F7F8F9] px-3 py-1.5 text-sm text-[#172B4D] focus:border-[#0C66E4] focus:bg-white focus:outline-none"
            >
              <option value="">All Statuses</option>
              {STATUSES.map((s) => (
                <option key={s.value} value={s.value}>
                  {s.label}
                </option>
              ))}
            </select>
            {hasActiveFilters && (
              <button
                type="button"
                onClick={clearFilters}
                className="shrink-0 rounded-[3px] border border-[#DFE1E6] bg-[#F1F2F4] px-3 py-1.5 text-xs font-semibold text-[#172B4D] hover:bg-[#DCDFE4]"
              >
                Clear
              </button>
            )}
          </div>
        </div>
      </div>
    </section>
  );
}
