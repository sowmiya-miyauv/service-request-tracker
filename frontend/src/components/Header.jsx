import { Plus } from 'lucide-react';

export default function Header({ onNewRequest, isFormOpen }) {
  return (
    <header className="border-b border-slate-200 bg-white">
      <div className="mx-auto flex max-w-7xl flex-col gap-4 px-4 py-5 sm:flex-row sm:items-center sm:justify-between sm:px-6 lg:px-8">
        <div>
          <h1 className="text-xl font-semibold tracking-tight text-slate-900 sm:text-2xl">
            Service Request Tracker
          </h1>
          <p className="mt-1 text-sm text-slate-500">
            Manage and track internal service requests
          </p>
        </div>

        <button
          type="button"
          onClick={onNewRequest}
          className="inline-flex items-center justify-center gap-2 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm transition-colors hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2"
        >
          <Plus className="h-4 w-4" aria-hidden="true" />
          {isFormOpen ? 'Close Form' : 'New Request'}
        </button>
      </div>
    </header>
  );
}
