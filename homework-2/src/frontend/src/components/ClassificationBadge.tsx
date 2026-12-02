import type { TicketCategory, TicketPriority, TicketStatus } from '../types/ticket';

export function formatIssueKey(id: string): string {
  const hex = id.replace(/[^a-f0-9]/gi, '').slice(0, 4).toUpperCase();
  return `SUP-${hex || '0001'}`;
}

export function getInitials(name: string | null | undefined): string {
  if (!name || !name.trim()) return '?';
  const cleaned = name.replace(/^agent_/, '').trim();
  const parts = cleaned.split(/[\s_.-]+/).filter(Boolean);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

const CATEGORY_STYLES: Record<TicketCategory, { label: string; cls: string }> = {
  account_access: { label: 'Account Access', cls: 'bg-[#F3F0FF] text-[#5E4DB2] border-[#DFD8FD]' },
  technical_issue: { label: 'Technical Issue', cls: 'bg-[#FFECEB] text-[#AE2E24] border-[#FFD5D2]' },
  billing_question: { label: 'Billing', cls: 'bg-[#FFF7D6] text-[#7F5F01] border-[#F5CD47]' },
  feature_request: { label: 'Feature Request', cls: 'bg-[#E9F2FF] text-[#0055CC] border-[#CCE0FF]' },
  bug_report: { label: 'Bug Report', cls: 'bg-[#FFF3EB] text-[#A54800] border-[#FEDEC8]' },
  other: { label: 'Other', cls: 'bg-[#F1F2F4] text-[#44546F] border-[#DFE1E6]' },
};

const PRIORITY_STYLES: Record<
  TicketPriority,
  { label: string; color: string; symbol: string; cls: string }
> = {
  urgent: { label: 'Urgent', color: 'text-[#C9372C]', symbol: '⇈', cls: 'text-[#C9372C]' },
  high: { label: 'High', color: 'text-[#E56910]', symbol: '↑', cls: 'text-[#E56910]' },
  medium: { label: 'Medium', color: 'text-[#E2B203]', symbol: '=', cls: 'text-[#946F00]' },
  low: { label: 'Low', color: 'text-[#0C66E4]', symbol: '↓', cls: 'text-[#0C66E4]' },
};

const STATUS_STYLES: Record<TicketStatus, { label: string; cls: string }> = {
  new: { label: 'NEW', cls: 'bg-[#DFE1E6] text-[#172B4D]' },
  in_progress: { label: 'IN PROGRESS', cls: 'bg-[#E9F2FF] text-[#0055CC]' },
  waiting_customer: { label: 'WAITING CUSTOMER', cls: 'bg-[#FFF7D6] text-[#7F5F01]' },
  resolved: { label: 'RESOLVED', cls: 'bg-[#DCFFF1] text-[#216E4E]' },
  closed: { label: 'CLOSED', cls: 'bg-[#F1F2F4] text-[#44546F]' },
};

export function CategoryBadge({ category }: { category: TicketCategory }) {
  const style = CATEGORY_STYLES[category] ?? CATEGORY_STYLES.other;
  return (
    <span
      className={`inline-flex items-center rounded-[3px] border px-2 py-0.5 text-[11px] font-semibold ${style.cls}`}
    >
      {style.label}
    </span>
  );
}

export function PriorityBadge({ priority }: { priority: TicketPriority }) {
  const style = PRIORITY_STYLES[priority] ?? PRIORITY_STYLES.medium;
  return (
    <span className={`inline-flex items-center gap-1 text-xs font-semibold ${style.cls}`}>
      <span aria-hidden="true" className={`text-sm leading-none font-bold ${style.color}`}>
        {style.symbol}
      </span>
      <span>{style.label}</span>
    </span>
  );
}

export function StatusBadge({ status }: { status: TicketStatus }) {
  const style = STATUS_STYLES[status] ?? STATUS_STYLES.new;
  return (
    <span
      className={`inline-flex items-center rounded-[3px] px-2 py-0.5 text-[11px] font-bold tracking-wide ${style.cls}`}
    >
      {style.label}
    </span>
  );
}

export function AssigneeAvatar({ name }: { name: string | null }) {
  if (!name) {
    return (
      <span className="inline-flex items-center gap-1.5 text-xs text-[#626F86]">
        <span className="inline-flex h-6 w-6 items-center justify-center rounded-full border border-dashed border-[#C1C7D0] text-[10px] text-[#626F86]">
          —
        </span>
        <span>Unassigned</span>
      </span>
    );
  }
  return (
    <span className="inline-flex items-center gap-1.5 text-xs font-medium text-[#172B4D]">
      <span className="inline-flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-[#0C66E4] text-[10px] font-bold text-white">
        {getInitials(name)}
      </span>
      <span className="truncate">{name}</span>
    </span>
  );
}
