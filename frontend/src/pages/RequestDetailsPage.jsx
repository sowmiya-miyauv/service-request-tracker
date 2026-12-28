import { useEffect, useState } from 'react';
import { useDispatch, useSelector } from 'react-redux';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { ArrowLeft, Check, CheckCircle2, Copy, Loader2, X } from 'lucide-react';
import Header from '../components/Header';
import PriorityBadge from '../components/PriorityBadge';
import StatusBadge from '../components/StatusBadge';
import ErrorMessage from '../components/ErrorMessage';
import RequestComments from '../components/RequestComments';
import { logout } from '../features/auth/authSlice';
import {
  addRequestComment,
  clearCommentErrors,
  clearComments,
  clearMessages,
  fetchRequestComments,
  updateServiceRequestStatus,
} from '../features/requests/requestsSlice';
import { extractApiError, getRequestById } from '../services/requestApi';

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
    second: '2-digit',
  }).format(date);
}

export default function RequestDetailsPage() {
  const { id } = useParams();
  const dispatch = useDispatch();
  const navigate = useNavigate();
  const { user } = useSelector((state) => state.auth);
  const {
    updatingIds,
    successMessage,
    error: sliceError,
    comments,
    commentsLoading,
    commentsError,
    addingComment,
    commentSubmitError,
    commentFieldErrors,
  } = useSelector((state) => state.requests);

  const [request, setRequest] = useState(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(null);
  const [copied, setCopied] = useState(false);

  const isAdmin = user?.role === 'Admin';
  const backPath = isAdmin ? '/admin' : '/employee';

  const loadRequest = async () => {
    setLoading(true);
    setLoadError(null);
    try {
      const data = await getRequestById(id);
      setRequest(data);
      dispatch(fetchRequestComments(data.id));
    } catch (error) {
      const parsed = extractApiError(error, 'Failed to load service request details.');
      setLoadError(parsed.message);
      setRequest(null);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadRequest();
    return () => {
      dispatch(clearMessages());
      dispatch(clearComments());
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  const handleCopyTicket = async () => {
    if (!request?.ticketNumber) return;
    try {
      if (navigator.clipboard && window.isSecureContext) {
        await navigator.clipboard.writeText(request.ticketNumber);
      } else {
        // Fallback for non-HTTPS origins (e.g., Tailscale/LAN HTTP).
        const textArea = document.createElement('textarea');
        textArea.value = request.ticketNumber;
        textArea.style.position = 'fixed';
        textArea.style.left = '-9999px';
        document.body.appendChild(textArea);
        textArea.focus();
        textArea.select();
        document.execCommand('copy');
        document.body.removeChild(textArea);
      }
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopied(false);
    }
  };

  const handleStatusUpdate = async (newStatus) => {
    if (!request) return;
    const result = await dispatch(updateServiceRequestStatus({ id: request.id, status: newStatus }));
    if (updateServiceRequestStatus.fulfilled.match(result)) {
      setRequest(result.payload);
    }
  };

  const handleAddComment = async (content) => {
    if (!request) return false;
    const result = await dispatch(addRequestComment({ requestId: request.id, content }));
    return addRequestComment.fulfilled.match(result);
  };

  const handleLogout = () => {
    dispatch(logout());
    navigate('/login', { replace: true });
  };

  const isUpdating = request ? Boolean(updatingIds[request.id]) : false;

  return (
    <div className="min-h-screen bg-slate-50">
      <Header
        subtitle="Service request details"
        user={user}
        onLogout={handleLogout}
      />

      <main className="mx-auto max-w-4xl space-y-6 px-4 py-6 sm:px-6 lg:px-8">
        <Link
          to={backPath}
          className="inline-flex items-center gap-1.5 text-sm font-medium text-slate-600 hover:text-slate-900"
        >
          <ArrowLeft className="h-4 w-4" aria-hidden="true" />
          Back to {isAdmin ? 'Admin Requests' : 'My Requests'}
        </Link>

        {successMessage && (
          <div
            role="status"
            className="flex items-center justify-between gap-3 rounded-lg border border-green-200 bg-green-50 px-4 py-3 text-sm text-green-800"
          >
            <div className="flex items-center gap-2.5">
              <CheckCircle2 className="h-4 w-4 shrink-0 text-green-600" aria-hidden="true" />
              <span>{successMessage}</span>
            </div>
            <button
              type="button"
              onClick={() => dispatch(clearMessages())}
              aria-label="Dismiss notification"
              className="rounded p-1 text-green-600 hover:bg-green-100 hover:text-green-800"
            >
              <X className="h-4 w-4" aria-hidden="true" />
            </button>
          </div>
        )}

        <ErrorMessage
          message={loadError || sliceError}
          onRetry={loadError ? loadRequest : undefined}
          onDismiss={sliceError ? () => dispatch(clearMessages()) : undefined}
        />

        {loading ? (
          <div className="flex flex-col items-center justify-center rounded-lg border border-slate-200 bg-white px-6 py-16 text-slate-500 shadow-sm">
            <Loader2 className="h-6 w-6 animate-spin text-blue-600" aria-hidden="true" />
            <p className="mt-3 text-sm">Loading request details...</p>
          </div>
        ) : request ? (
          <article className="overflow-hidden rounded-lg border border-slate-200 bg-white shadow-sm">
            <div className="flex flex-col gap-4 border-b border-slate-200 px-6 py-5 sm:flex-row sm:items-start sm:justify-between">
              <div>
                <div className="flex flex-wrap items-center gap-2.5">
                  <span className="inline-flex items-center rounded-md bg-blue-50 px-3 py-1 font-mono text-sm font-semibold text-blue-700 ring-1 ring-inset ring-blue-200">
                    {request.ticketNumber}
                  </span>
                  <button
                    type="button"
                    onClick={handleCopyTicket}
                    className="inline-flex items-center gap-1.5 rounded-md border border-slate-300 bg-white px-2.5 py-1 text-xs font-medium text-slate-700 shadow-sm transition-colors hover:bg-slate-50"
                  >
                    {copied ? (
                      <>
                        <Check className="h-3.5 w-3.5 text-green-600" aria-hidden="true" />
                        Copied
                      </>
                    ) : (
                      <>
                        <Copy className="h-3.5 w-3.5" aria-hidden="true" />
                        Copy Ticket #
                      </>
                    )}
                  </button>
                </div>

                <h2 className="mt-3 text-xl font-semibold text-slate-900">{request.title}</h2>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <PriorityBadge priority={request.priority} />
                <StatusBadge status={request.status} />
              </div>
            </div>

            <div className="space-y-6 px-6 py-5">
              <div>
                <h3 className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                  Description
                </h3>
                <p className="mt-2 whitespace-pre-wrap break-words text-sm leading-relaxed text-slate-700">
                  {request.description}
                </p>
              </div>

              <dl className="grid grid-cols-1 gap-4 border-t border-slate-100 pt-5 text-sm sm:grid-cols-2 lg:grid-cols-4">
                <div>
                  <dt className="text-xs font-medium text-slate-500">Category</dt>
                  <dd className="mt-1 font-medium text-slate-900">
                    {request.categoryName || 'Other'}
                  </dd>
                </div>
                <div>
                  <dt className="text-xs font-medium text-slate-500">Internal ID</dt>
                  <dd className="mt-1 font-mono text-xs text-slate-700">#{request.id}</dd>
                </div>
                <div>
                  <dt className="text-xs font-medium text-slate-500">Created At</dt>
                  <dd className="mt-1 text-slate-700">{formatTimestamp(request.createdAt)}</dd>
                </div>
                <div>
                  <dt className="text-xs font-medium text-slate-500">Last Updated</dt>
                  <dd className="mt-1 text-slate-700">{formatTimestamp(request.updatedAt)}</dd>
                </div>
              </dl>

              {isAdmin && (
                <div className="flex flex-col gap-4 border-t border-slate-100 pt-5 sm:flex-row sm:items-center sm:justify-between">
                  <div className="text-sm">
                    <span className="text-xs font-medium text-slate-500">Requested By</span>
                    <div className="mt-0.5">
                      {request.createdByName || request.createdByEmail ? (
                        <span className="font-medium text-slate-900">
                          {request.createdByName || 'Employee'}
                          {request.createdByEmail && (
                            <span className="ml-1.5 font-normal text-slate-500">
                              ({request.createdByEmail})
                            </span>
                          )}
                        </span>
                      ) : (
                        <span className="italic text-slate-400">Legacy record</span>
                      )}
                    </div>
                  </div>

                  <div>
                    {request.status === 'Open' && (
                      <button
                        type="button"
                        disabled={isUpdating}
                        onClick={() => handleStatusUpdate('InProgress')}
                        className="inline-flex items-center gap-1.5 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-blue-700 disabled:cursor-not-allowed disabled:bg-blue-400"
                      >
                        {isUpdating && <Loader2 className="h-4 w-4 animate-spin" />}
                        {isUpdating ? 'Updating...' : 'Start Progress'}
                      </button>
                    )}
                    {request.status === 'InProgress' && (
                      <button
                        type="button"
                        disabled={isUpdating}
                        onClick={() => handleStatusUpdate('Resolved')}
                        className="inline-flex items-center gap-1.5 rounded-md bg-green-600 px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-green-700 disabled:cursor-not-allowed disabled:bg-green-400"
                      >
                        {isUpdating && <Loader2 className="h-4 w-4 animate-spin" />}
                        {isUpdating ? 'Updating...' : 'Resolve Request'}
                      </button>
                    )}
                    {request.status === 'Resolved' && (
                      <span className="text-xs font-medium text-slate-400">
                        This request is resolved and cannot be modified.
                      </span>
                    )}
                  </div>
                </div>
              )}
            </div>
          </article>
        ) : null}

        {!loading && request && (
          <RequestComments
            comments={comments}
            loading={commentsLoading}
            error={commentsError}
            onRetry={() => dispatch(fetchRequestComments(request.id))}
            onSubmit={handleAddComment}
            submitting={addingComment}
            submitError={commentSubmitError}
            submitFieldErrors={commentFieldErrors}
            onClearSubmitError={() => dispatch(clearCommentErrors())}
          />
        )}
      </main>
    </div>
  );
}
