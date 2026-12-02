import { useToast } from '../context/ToastContext';

const TOAST_STYLES = {
  success: 'border-emerald-300 bg-emerald-50 text-emerald-950',
  error: 'border-rose-300 bg-rose-50 text-rose-950',
  warning: 'border-amber-300 bg-amber-50 text-amber-950',
  info: 'border-indigo-300 bg-indigo-50 text-indigo-950',
};

export function ToastContainer() {
  const { toasts, removeToast } = useToast();

  if (toasts.length === 0) {
    return null;
  }

  return (
    <div
      aria-live="polite"
      className="fixed right-4 bottom-4 z-50 flex w-full max-w-sm flex-col gap-2"
    >
      {toasts.map((toast) => (
        <div
          key={toast.id}
          role={toast.kind === 'error' ? 'alert' : 'status'}
          className={`flex items-start justify-between gap-3 rounded-xl border px-4 py-3 text-sm shadow-lg ${TOAST_STYLES[toast.kind]}`}
        >
          <span>{toast.message}</span>
          <button
            type="button"
            onClick={() => removeToast(toast.id)}
            aria-label="Dismiss notification"
            className="text-xs font-bold opacity-70 hover:opacity-100"
          >
            ✕
          </button>
        </div>
      ))}
    </div>
  );
}
