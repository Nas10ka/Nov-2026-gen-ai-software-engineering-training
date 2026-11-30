import { useTickets } from '../context/TicketContext';

export function ConnectionBanner() {
  const { state, retryConnection } = useTickets();

  if (state.serverStatus === 'online' && !state.error) {
    return null;
  }

  const isOffline = state.serverStatus === 'offline';
  const isUnreachable = state.serverStatus === 'unreachable';

  return (
    <div
      role="alert"
      data-testid="connection-banner"
      className="border-b border-amber-300 bg-amber-50 px-4 py-3 text-amber-950"
    >
      <div className="mx-auto flex max-w-7xl flex-wrap items-center justify-between gap-3">
        <div className="flex items-center gap-2 text-sm">
          <span className="inline-flex h-2.5 w-2.5 rounded-full bg-amber-600" />
          <strong className="font-semibold">
            {isOffline
              ? 'Browser offline'
              : isUnreachable
                ? 'Backend server unreachable'
                : 'Sync warning'}
            :
          </strong>
          <span>
            {state.error ||
              'Unable to connect to the ticket API. Any unsaved form inputs and selected files are preserved.'}
          </span>
        </div>
        <button
          type="button"
          onClick={() => void retryConnection()}
          className="rounded-md bg-amber-900 px-3 py-1.5 text-xs font-semibold text-white transition hover:bg-amber-800"
        >
          Retry Connection
        </button>
      </div>
    </div>
  );
}
