import { useState } from 'react';
import { TicketProvider, useTickets } from './context/TicketContext';
import { ToastProvider } from './context/ToastContext';
import type { Ticket, TicketStatus } from './types/ticket';
import { Header } from './components/Header';
import { ConnectionBanner } from './components/ConnectionBanner';
import { JiraSidebar, type ViewMode } from './components/JiraSidebar';
import { StatsBar } from './components/StatsBar';
import { FilterBar } from './components/FilterBar';
import { TicketList } from './components/TicketList';
import { TicketBoard } from './components/TicketBoard';
import { TicketDetailDrawer } from './components/TicketDetailDrawer';
import { TicketFormModal } from './components/TicketFormModal';
import { BulkImportModal } from './components/BulkImportModal';
import { ToastContainer } from './components/ToastContainer';

export function SupportDashboard() {
  const { state, selectTicket, deleteTicket, autoClassifyTicket, updateTicket } = useTickets();
  const [viewMode, setViewMode] = useState<ViewMode>('list');
  const [formOpen, setFormOpen] = useState(false);
  const [editingTicket, setEditingTicket] = useState<Ticket | null>(null);
  const [importOpen, setImportOpen] = useState(false);
  const [classifyingId, setClassifyingId] = useState<string | null>(null);

  const handleCreateClick = () => {
    setEditingTicket(null);
    setFormOpen(true);
  };

  const handleEditClick = (ticket: Ticket) => {
    setEditingTicket(ticket);
    setFormOpen(true);
  };

  const handleDeleteClick = async (ticket: Ticket) => {
    try {
      await deleteTicket(ticket.id);
    } catch {
      // Handled by TicketContext toast & status
    }
  };

  const handleAutoClassify = async (ticket: Ticket) => {
    setClassifyingId(ticket.id);
    try {
      await autoClassifyTicket(ticket.id);
    } catch {
      // Handled by TicketContext toast & status
    } finally {
      setClassifyingId(null);
    }
  };

  const handleStatusChange = async (ticket: Ticket, status: TicketStatus) => {
    try {
      await updateTicket(ticket.id, { status });
    } catch {
      // Handled by TicketContext toast & status
    }
  };

  return (
    <div className="min-h-screen bg-[#F7F8F9]">
      <Header onNewTicket={handleCreateClick} onBulkImport={() => setImportOpen(true)} />
      <ConnectionBanner />

      <div className="mx-auto flex max-w-[1600px] flex-col lg:flex-row">
        <JiraSidebar viewMode={viewMode} onChangeViewMode={setViewMode} />

        <main className="min-w-0 flex-1 space-y-4 px-4 py-5 sm:px-6">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <p className="text-xs font-medium text-[#626F86]">Projects / Customer Support</p>
              <h2 className="text-xl font-bold text-[#172B4D]">
                {viewMode === 'list' ? 'Queues & Issue Navigator' : 'Service Board'}
              </h2>
            </div>
          </div>

          <StatsBar />
          <FilterBar />

          {viewMode === 'list' ? (
            <TicketList
              onEdit={handleEditClick}
              onDelete={(t) => void handleDeleteClick(t)}
              onAutoClassify={handleAutoClassify}
              classifyingId={classifyingId}
            />
          ) : (
            <TicketBoard onStatusChange={handleStatusChange} />
          )}
        </main>
      </div>

      <TicketDetailDrawer
        ticket={state.selectedTicket}
        onClose={() => selectTicket(null)}
        onEdit={handleEditClick}
        onAutoClassify={handleAutoClassify}
        onStatusChange={handleStatusChange}
        classifying={classifyingId !== null && state.selectedTicket?.id === classifyingId}
      />

      <TicketFormModal
        isOpen={formOpen}
        editingTicket={editingTicket}
        onClose={() => setFormOpen(false)}
      />

      <BulkImportModal isOpen={importOpen} onClose={() => setImportOpen(false)} />

      <ToastContainer />
    </div>
  );
}

export default function App() {
  return (
    <ToastProvider>
      <TicketProvider>
        <SupportDashboard />
      </TicketProvider>
    </ToastProvider>
  );
}
