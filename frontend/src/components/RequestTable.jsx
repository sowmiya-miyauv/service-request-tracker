import { Inbox, Loader2 } from 'lucide-react';
import { Link } from 'react-router-dom';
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
  selectedCategoryId = 'All',
  searchQuery = '',
  onClearSearch,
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

  const trimmedSearch = typeof searchQuery === 'string' ? searchQuery.trim() : '';
  const hasSearch = trimmedSearch !== '';

  if (requests.length === 0) {
    const isFiltered =
      (selectedFilter !== 'All' || selectedCategoryId !== 'All' || hasSearch) && totalCount > 0;
    const filterLabel = selectedFilter === 'InProgress' ? 'In Progress' : selectedFilter;

    return (
      <div className="flex flex-col items-center justify-center rounded-b-lg px-6 py-16 text-center">
        <div className="flex h-12 w-12 items-center justify-center rounded-full bg-slate-100 text-slate-400">
          <Inbox className="h-6 w-6" aria-hidden="true" />
        </div>
        <h3 className="mt-3 text-sm font-semibold text-slate-900">
          {hasSearch
            ? 'No service requests match your search.'
            : isFiltered
              ? 'No matching requests'
              : 'No service requests yet'}
        </h3>
        <p className="mt-1 max-w-sm text-sm text-slate-500">
          {hasSearch
            ? `No requests matched "${trimmedSearch}"${
                selectedFilter !== 'All' || selectedCategoryId !== 'All'
                  ? ' with the active filters'
                  : ''
              }.`
            : isFiltered
              ? selectedFilter !== 'All' && selectedCategoryId !== 'All'
                ? `There are no ${filterLabel} requests in the selected category.`
                : selectedCategoryId !== 'All'
                  ? 'There are no requests in the selected category.'
                  : `There are currently no requests with status ${filterLabel}. Try selecting another filter.`
              : isAdmin
                ? 'No employees have submitted service requests yet.'
                : 'Click "New Request" above to submit your first internal service request.'}
        </p>
        {hasSearch && onClearSearch && (
          <button
            type="button"
            onClick={onClearSearch}
            className="mt-4 inline-flex items-center rounded-md border border-slate-300 bg-white px-3.5 py-1.5 text-sm font-medium text-slate-700 shadow-sm hover:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-blue-500"
          >
            Clear search
          </button>
        )}
      </div>
    );
  }

  return (
    <div className="overflow-x-auto">
      <table
        className={`min-w-full divide-y divide-slate-200 text-left text-sm transition-opacity ${
          loading ? 'opacity-60' : 'opacity-100'
        }`}
      >
        <thead className="bg-slate-50">
          <tr>
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              Ticket #
            </th>
            <th scope="col" className="min-w-[180px] px-4 py-3 font-medium text-slate-600">
              Title
            </th>
            <th scope="col" className="min-w-[190px] px-4 py-3 font-medium text-slate-600">
              Description
            </th>
            <th scope="col" className="whitespace-nowrap px-4 py-3 font-medium text-slate-600">
              Category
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
                <td className="whitespace-nowrap px-4 py-3.5">
                  <Link
                    to={`/requests/${request.id}`}
                    className="inline-flex items-center rounded bg-slate-100 px-2 py-0.5 font-mono text-xs font-semibold text-blue-700 ring-1 ring-inset ring-slate-200 transition-colors hover:bg-blue-50 hover:ring-blue-200"
                  >
                    {request.ticketNumber}
                  </Link>
                </td>
                <td className="px-4 py-3.5 font-medium text-slate-900">
                  <Link to={`/requests/${request.id}`} className="hover:text-blue-700 hover:underline">
                    {request.title}
                  </Link>
                </td>
                <td className="px-4 py-3.5 text-slate-600">
                  <p className="line-clamp-3 whitespace-pre-wrap break-words">
                    {request.description}
                  </p>
                </td>
                <td className="whitespace-nowrap px-4 py-3.5">
                  <span className="inline-flex items-center rounded-md bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-700 ring-1 ring-inset ring-slate-200">
                    {request.categoryName || 'Other'}
                  </span>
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
