import { Inbox, Loader2 } from 'lucide-react';
import PriorityBadge from './PriorityBadge';
import StatusBadge from './StatusBadge';

function formatTimestamp(value) {
  if (!value) return '—';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '—';

  return new Intl.DateTimeFormat(undefined, {
    year: 'numeric',
    month: 'short',
    day: '2-digit',
    hour: '2-digit',
    minute: '2-digit',
  }).format(date);
}

const PROGRESS_LABELS = {
  Open: 'Awaiting review',
  InProgress: 'In progress',
  Resolved: 'Completed',
};

export default function RequestTable({
  requests,
  loading,
  selectedFilter,
  updatingIds = {},
  onUpdateStatus,
  totalCount,
  isAdmin = false,
}) {
  if (loading && requests.length === 0) {
    return (
      <div className="flex flex-col items-center justify-center rounded-b-lg px-6 py-16 text-slate-500">
        <Loader2 className="h-6 w-6 animate-spin text-blue-600" aria-hidden="true" />
        <p className="mt-3 text-sm">Loading service requests...</p>
      </div>
    );
  }

  if (requests.length === 0) {
    const isFiltered = selectedFilter !== 'All' && totalCount > 0;
    const filterLabel = selectedFilter === 'InProgress' ? 'In Progress' : selectedFilter;

    return (
      <div className="flex flex-col items-center justify-center rounded-b-lg px-6 py-16 text-center">
        <div className="flex h-12 w-12 items-center justify-center rounded-full bg-slate-100 text-slate-400">
          <Inbox className="h-6 w-6" aria-hidden="true" />
        </div>
        <h3 className="mt-3 text-sm font-semibold text-slate-900">
          {isFiltered ? `No ${filterLabel} requests` : 'No service requests yet'}
        </h3>
        <p className="mt-1 max-w-sm text-sm text-slate-500">
          {isFiltered
            ? `There are currently no requests with status ${filterLabel}. Try selecting another filter.`
            : isAdmin
              ? 'No employees have submitted service requests yet.'
              : 'Click "New Request" above to submit your first internal service request.'}
        </p>
      </div>
    );
  }

  return (
    <div className="overflow-x-auto">
      <table className="min-w-full divide-y divide-slate-200 text-left text-sm">
        <thead className="bg-slate-50">
          <tr>
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              ID
            </th>
            <th scope="col" className="min-w-[180px] px-4 py-3 font-medium text-slate-600">
              Title
            </th>
            <th scope="col" className="min-w-[220px] px-4 py-3 font-medium text-slate-600">
              Description
            </th>
            {isAdmin && (
              <th scope="col" className="min-w-[160px] px-4 py-3 font-medium text-slate-600">
                Requested By
              </th>
            )}
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              Priority
            </th>
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              Status
            </th>
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              Created
            </th>
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              Updated
            </th>
            <th
              scope="col"
              className="whitespace-nowrap px-4 py-3 text-right font-medium text-slate-600"
            >
              {isAdmin ? 'Actions' : 'Progress'}
            </th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-200 bg-white">
          {requests.map((request) => {
            const isUpdating = Boolean(updatingIds[request.id]);

            return (
              <tr key={request.id} className="align-top transition-colors hover:bg-slate-50/70">
                <td className="whitespace-nowrap px-4 py-3.5 font-mono text-xs font-medium text-slate-500">
                  #{request.id}
                </td>
                <td className="px-4 py-3.5 font-medium text-slate-900">{request.title}</td>
                <td className="px-4 py-3.5 text-slate-600">
                  <p className="line-clamp-3 whitespace-pre-wrap break-words">
                    {request.description}
                  </p>
                </td>
                {isAdmin && (
                  <td className="px-4 py-3.5 text-xs">
                    {request.createdByName || request.createdByEmail ? (
                      <div>
                        <p className="font-medium text-slate-800">
                          {request.createdByName || 'Employee'}
                        </p>
                        {request.createdByEmail && (
                          <p className="text-slate-500">{request.createdByEmail}</p>
                        )}
                      </div>
                    ) : (
                      <span className="italic text-slate-400">Legacy record</span>
                    )}
                  </td>
                )}
                <td className="whitespace-nowrap px-4 py-3.5">
                  <PriorityBadge priority={request.priority} />
                </td>
                <td className="whitespace-nowrap px-4 py-3.5">
                  <StatusBadge status={request.status} />
                </td>
                <td className="whitespace-nowrap px-4 py-3.5 text-xs text-slate-500">
                  {formatTimestamp(request.createdAt)}
                </td>
                <td className="whitespace-nowrap px-4 py-3.5 text-xs text-slate-500">
                  {formatTimestamp(request.updatedAt)}
                </td>
                <td className="whitespace-nowrap px-4 py-3.5 text-right">
                  {isAdmin ? (
                    <>
                      {request.status === 'Open' && (
                        <button
                          type="button"
                          disabled={isUpdating}
                          onClick={() => onUpdateStatus(request.id, 'InProgress')}
                          className="inline-flex items-center gap-1.5 rounded-md border border-blue-200 bg-blue-50 px-3 py-1.5 text-xs font-medium text-blue-700 transition-colors hover:bg-blue-100 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:cursor-not-allowed disabled:opacity-60"
                        >
                          {isUpdating && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                          {isUpdating ? 'Updating...' : 'Start Progress'}
                        </button>
                      )}
                      {request.status === 'InProgress' && (
                        <button
                          type="button"
                          disabled={isUpdating}
                          onClick={() => onUpdateStatus(request.id, 'Resolved')}
                          className="inline-flex items-center gap-1.5 rounded-md border border-green-200 bg-green-50 px-3 py-1.5 text-xs font-medium text-green-700 transition-colors hover:bg-green-100 focus:outline-none focus:ring-2 focus:ring-green-500 disabled:cursor-not-allowed disabled:opacity-60"
                        >
                          {isUpdating && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                          {isUpdating ? 'Updating...' : 'Resolve'}
                        </button>
                      )}
                      {request.status === 'Resolved' && (
                        <span className="text-xs text-slate-400">Completed</span>
                      )}
                    </>
                  ) : (
                    <span className="text-xs text-slate-500">
                      {PROGRESS_LABELS[request.status] || request.status}
                    </span>
                  )}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}
