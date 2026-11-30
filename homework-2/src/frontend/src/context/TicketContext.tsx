import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useReducer,
  useRef,
  type ReactNode,
} from 'react';
import { ApiError, ticketsApi } from '../api/ticketsApi';
import type {
  BulkImportResult,
  ClassificationResponse,
  CreateTicketPayload,
  Ticket,
  TicketFilters,
  UpdateTicketPayload,
} from '../types/ticket';
import { useToast } from './ToastContext';

export type ServerStatus = 'online' | 'unreachable' | 'offline';

interface TicketState {
  tickets: Ticket[];
  selectedTicket: Ticket | null;
  filters: TicketFilters;
  loading: boolean;
  error: string | null;
  serverStatus: ServerStatus;
}

type TicketAction =
  | { type: 'FETCH_START' }
  | { type: 'FETCH_SUCCESS'; tickets: Ticket[] }
  | { type: 'FETCH_ERROR'; error: string; serverStatus: ServerStatus }
  | { type: 'SET_FILTERS'; filters: TicketFilters }
  | { type: 'SELECT_TICKET'; ticket: Ticket | null }
  | { type: 'UPSERT_TICKET'; ticket: Ticket }
  | { type: 'REMOVE_TICKET'; id: string }
  | { type: 'SET_SERVER_STATUS'; status: ServerStatus };

const initialFilters: TicketFilters = {
  category: '',
  priority: '',
  status: '',
  search: '',
};

const initialState: TicketState = {
  tickets: [],
  selectedTicket: null,
  filters: initialFilters,
  loading: false,
  error: null,
  serverStatus: typeof navigator !== 'undefined' && navigator.onLine === false ? 'offline' : 'online',
};

function ticketReducer(state: TicketState, action: TicketAction): TicketState {
  switch (action.type) {
    case 'FETCH_START':
      return { ...state, loading: true, error: null };
    case 'FETCH_SUCCESS': {
      const selected = state.selectedTicket
        ? action.tickets.find((t) => t.id === state.selectedTicket!.id) ?? state.selectedTicket
        : null;
      return {
        ...state,
        loading: false,
        error: null,
        serverStatus: typeof navigator !== 'undefined' && navigator.onLine === false ? 'offline' : 'online',
        tickets: action.tickets,
        selectedTicket: selected,
      };
    }
    case 'FETCH_ERROR':
      return {
        ...state,
        loading: false,
        error: action.error,
        serverStatus: action.serverStatus,
      };
    case 'SET_FILTERS':
      return { ...state, filters: action.filters };
    case 'SELECT_TICKET':
      return { ...state, selectedTicket: action.ticket };
    case 'UPSERT_TICKET': {
      const remaining = state.tickets.filter(t => t.id !== action.ticket.id);
      const tickets = matchesFilters(action.ticket, state.filters)
        ? [action.ticket, ...remaining].sort((a, b) => b.created_at.localeCompare(a.created_at) || a.id.localeCompare(b.id))
        : remaining;
      const selectedTicket =
        state.selectedTicket?.id === action.ticket.id ? action.ticket : state.selectedTicket;
      return { ...state, tickets, selectedTicket, serverStatus: 'online', error: null };
    }
    case 'REMOVE_TICKET':
      return {
        ...state,
        tickets: state.tickets.filter((t) => t.id !== action.id),
        selectedTicket: state.selectedTicket?.id === action.id ? null : state.selectedTicket,
      };
    case 'SET_SERVER_STATUS':
      return { ...state, serverStatus: action.status };
  }
}

interface TicketContextValue {
  state: TicketState;
  fetchTickets: (overrideFilters?: TicketFilters) => Promise<void>;
  setFilters: (filters: TicketFilters) => void;
  clearFilters: () => void;
  selectTicket: (ticket: Ticket | null) => void;
  createTicket: (payload: CreateTicketPayload) => Promise<Ticket>;
  updateTicket: (id: string, payload: UpdateTicketPayload) => Promise<Ticket>;
  deleteTicket: (id: string) => Promise<void>;
  autoClassifyTicket: (id: string) => Promise<ClassificationResponse>;
  importTickets: (file: File, autoClassify: boolean, idempotencyKey: string) => Promise<BulkImportResult>;
  retryConnection: () => Promise<void>;
}

const TicketContext = createContext<TicketContextValue | null>(null);

function classifyConnectivityStatus(err: unknown): ServerStatus {
  if (typeof navigator !== 'undefined' && navigator.onLine === false) {
    return 'offline';
  }
  if (err instanceof ApiError && (err.kind === 'NETWORK_UNREACHABLE' || err.kind === 'TIMEOUT')) {
    return 'unreachable';
  }
  return 'online';
}

function matchesFilters(ticket: Ticket, filters: TicketFilters): boolean {
  if (filters.category && filters.category !== ticket.category) return false;
  if (filters.priority && filters.priority !== ticket.priority) return false;
  if (filters.status && filters.status !== ticket.status) return false;
  const search = filters.search?.trim().toLowerCase();
  return !search || [ticket.subject, ticket.description, ticket.customer_name, ticket.customer_email,
    ticket.customer_id, ...ticket.tags].some(value => value.toLowerCase().includes(search));
}

export function TicketProvider({ children }: { children: ReactNode }) {
  const [state, dispatch] = useReducer(ticketReducer, initialState);
  const { addToast } = useToast();
  const filtersRef = useRef(state.filters);
  const requestVersion = useRef(0);
  filtersRef.current = state.filters;

  const fetchTickets = useCallback(
    async (overrideFilters?: TicketFilters) => {
      const activeFilters = overrideFilters ?? filtersRef.current;
      const version = ++requestVersion.current;
      dispatch({ type: 'FETCH_START' });
      try {
        const tickets = await ticketsApi.list(activeFilters);
        if (version === requestVersion.current) dispatch({ type: 'FETCH_SUCCESS', tickets });
      } catch (err) {
        if (version !== requestVersion.current) return;
        const message = err instanceof Error ? err.message : 'Failed to load tickets.';
        dispatch({
          type: 'FETCH_ERROR',
          error: message,
          serverStatus: classifyConnectivityStatus(err),
        });
      }
    },
    [],
  );

  useEffect(() => {
    void fetchTickets(state.filters);
  }, [fetchTickets, state.filters]);

  useEffect(() => {
    const handleOffline = () => {
      dispatch({ type: 'SET_SERVER_STATUS', status: 'offline' });
      addToast('warning', 'Browser went offline. Pending edits are preserved.');
    };
    const handleOnline = () => {
      dispatch({ type: 'SET_SERVER_STATUS', status: 'online' });
      void fetchTickets(state.filters);
    };
    window.addEventListener('offline', handleOffline);
    window.addEventListener('online', handleOnline);
    return () => {
      window.removeEventListener('offline', handleOffline);
      window.removeEventListener('online', handleOnline);
    };
  }, [addToast, fetchTickets, state.filters]);

  const setFilters = useCallback((filters: TicketFilters) => {
    ++requestVersion.current;
    filtersRef.current = filters;
    dispatch({ type: 'SET_FILTERS', filters });
  }, []);

  const clearFilters = useCallback(() => {
    ++requestVersion.current;
    filtersRef.current = initialFilters;
    dispatch({ type: 'SET_FILTERS', filters: initialFilters });
  }, []);

  const selectTicket = useCallback((ticket: Ticket | null) => {
    dispatch({ type: 'SELECT_TICKET', ticket });
  }, []);

  const createTicket = useCallback(
    async (payload: CreateTicketPayload): Promise<Ticket> => {
      try {
        const created = await ticketsApi.create(payload);
        ++requestVersion.current;
        dispatch({ type: 'UPSERT_TICKET', ticket: created });
        await fetchTickets();
        addToast('success', `Ticket "${created.subject}" created.`);
        return created;
      } catch (err) {
        const status = classifyConnectivityStatus(err);
        if (status !== 'online') {
          dispatch({ type: 'SET_SERVER_STATUS', status });
        }
        const msg = err instanceof Error ? err.message : 'Failed to create ticket.';
        addToast('error', msg);
        throw err;
      }
    },
    [addToast, fetchTickets],
  );

  const updateTicket = useCallback(
    async (id: string, payload: UpdateTicketPayload): Promise<Ticket> => {
      try {
        const updated = await ticketsApi.update(id, payload);
        ++requestVersion.current;
        dispatch({ type: 'UPSERT_TICKET', ticket: updated });
        await fetchTickets();
        addToast('success', `Ticket "${updated.subject}" updated.`);
        return updated;
      } catch (err) {
        const status = classifyConnectivityStatus(err);
        if (status !== 'online') {
          dispatch({ type: 'SET_SERVER_STATUS', status });
        }
        const msg = err instanceof Error ? err.message : 'Failed to update ticket.';
        addToast('error', msg);
        throw err;
      }
    },
    [addToast, fetchTickets],
  );

  const deleteTicket = useCallback(
    async (id: string): Promise<void> => {
      try {
        await ticketsApi.delete(id);
        ++requestVersion.current;
        dispatch({ type: 'REMOVE_TICKET', id });
        await fetchTickets();
        addToast('success', 'Ticket deleted.');
      } catch (err) {
        const status = classifyConnectivityStatus(err);
        if (status !== 'online') {
          dispatch({ type: 'SET_SERVER_STATUS', status });
        }
        const msg = err instanceof Error ? err.message : 'Failed to delete ticket.';
        addToast('error', msg);
        throw err;
      }
    },
    [addToast, fetchTickets],
  );

  const autoClassifyTicket = useCallback(
    async (id: string): Promise<ClassificationResponse> => {
      try {
        const classification = await ticketsApi.autoClassify(id);
        const refreshed = await ticketsApi.getById(id);
        ++requestVersion.current;
        dispatch({ type: 'UPSERT_TICKET', ticket: refreshed });
        await fetchTickets();
        addToast(
          'success',
          `Classified as ${classification.category} (${classification.priority}, ${Math.round(classification.confidence * 100)}% confidence).`,
        );
        return classification;
      } catch (err) {
        const status = classifyConnectivityStatus(err);
        if (status !== 'online') {
          dispatch({ type: 'SET_SERVER_STATUS', status });
        }
        const msg = err instanceof Error ? err.message : 'Auto-classification failed.';
        addToast('error', msg);
        throw err;
      }
    },
    [addToast, fetchTickets],
  );

  const importTickets = useCallback(
    async (file: File, autoClassify: boolean, idempotencyKey: string): Promise<BulkImportResult> => {
      try {
        const result = await ticketsApi.importFile(file, autoClassify, idempotencyKey);
        await fetchTickets();
        if (result.idempotent_replay) {
          addToast(
            'info',
            `Upload recovered safely without duplicates (${result.successful} tickets already imported).`,
          );
        } else {
          addToast(
            result.failed > 0 ? 'warning' : 'success',
            `Imported ${result.successful}/${result.total_records} tickets${result.skipped_duplicates > 0 ? ` (${result.skipped_duplicates} duplicates skipped)` : ''}.`,
          );
        }
        return result;
      } catch (err) {
        const status = classifyConnectivityStatus(err);
        if (status !== 'online') {
          dispatch({ type: 'SET_SERVER_STATUS', status });
        }
        const msg = err instanceof Error ? err.message : 'Bulk import failed.';
        addToast('error', msg);
        throw err;
      }
    },
    [addToast, fetchTickets, state.filters],
  );

  const retryConnection = useCallback(async () => {
    try {
      await ticketsApi.checkHealth();
      dispatch({ type: 'SET_SERVER_STATUS', status: 'online' });
      await fetchTickets();
      addToast('success', 'Connected to support ticket server.');
    } catch (err) {
      const msg = err instanceof Error ? err.message : 'Server still unreachable.';
      dispatch({
        type: 'FETCH_ERROR',
        error: msg,
        serverStatus: classifyConnectivityStatus(err),
      });
      addToast('error', msg);
    }
  }, [addToast, fetchTickets, state.filters]);

  return (
    <TicketContext.Provider
      value={{
        state,
        fetchTickets,
        setFilters,
        clearFilters,
        selectTicket,
        createTicket,
        updateTicket,
        deleteTicket,
        autoClassifyTicket,
        importTickets,
        retryConnection,
      }}
    >
      {children}
    </TicketContext.Provider>
  );
}

export function useTickets(): TicketContextValue {
  const ctx = useContext(TicketContext);
  if (!ctx) {
    throw new Error('useTickets must be used within a TicketProvider.');
  }
  return ctx;
}
