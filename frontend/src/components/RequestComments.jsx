import { useState } from 'react';
import { Loader2, MessageSquare, Send } from 'lucide-react';
import ErrorMessage from './ErrorMessage';

const MAX_COMMENT_LENGTH = 2000;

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

function getRoleBadgeClasses(role) {
  if (role === 'Admin') {
    return 'bg-blue-50 text-blue-700 ring-blue-200';
  }
  return 'bg-slate-100 text-slate-700 ring-slate-200';
}

export default function RequestComments({
  comments = [],
  loading = false,
  error = null,
  onRetry,
  onSubmit,
  submitting = false,
  submitError = null,
  submitFieldErrors = {},
  onClearSubmitError,
}) {
  const [content, setContent] = useState('');
  const [validationError, setValidationError] = useState('');

  const handleChange = (event) => {
    setContent(event.target.value);
    if (validationError) {
      setValidationError('');
    }
    if (submitError || submitFieldErrors.content) {
      onClearSubmitError?.();
    }
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    const trimmed = content.trim();
    if (!trimmed) {
      setValidationError('Comment content is required.');
      return;
    }
    if (trimmed.length > MAX_COMMENT_LENGTH) {
      setValidationError(`Comment cannot exceed ${MAX_COMMENT_LENGTH} characters.`);
      return;
    }

    setValidationError('');
    const ok = await onSubmit(trimmed);
    if (ok) {
      setContent('');
    }
  };

  const fieldError = validationError || submitFieldErrors.content || '';
  const showBannerError = submitError && !submitFieldErrors.content;

  return (
    <section className="overflow-hidden rounded-lg border border-slate-200 bg-white shadow-sm">
      <div className="flex items-center justify-between border-b border-slate-200 px-6 py-4">
        <div className="flex items-center gap-2">
          <MessageSquare className="h-4 w-4 text-slate-500" aria-hidden="true" />
          <h3 className="text-sm font-semibold text-slate-900">Comments</h3>
          {!loading && (
            <span className="inline-flex items-center rounded-full bg-slate-100 px-2 py-0.5 text-xs font-medium text-slate-600">
              {comments.length}
            </span>
          )}
        </div>
      </div>

      <div className="space-y-5 px-6 py-5">
        <ErrorMessage message={error} onRetry={onRetry} />

        {loading ? (
          <div className="flex items-center justify-center gap-2 py-8 text-sm text-slate-500">
            <Loader2 className="h-4 w-4 animate-spin text-blue-600" aria-hidden="true" />
            <span>Loading comments...</span>
          </div>
        ) : comments.length === 0 && !error ? (
          <div className="rounded-lg border border-dashed border-slate-200 bg-slate-50/70 px-4 py-8 text-center">
            <p className="text-sm font-medium text-slate-600">No comments yet</p>
            <p className="mt-1 text-xs text-slate-500">
              Add a comment below to communicate about this request.
            </p>
          </div>
        ) : (
          <ul className="space-y-4" aria-label="Request comments">
            {comments.map((comment) => {
              const isAdminComment = comment.userRole === 'Admin';
              return (
                <li
                  key={comment.id}
                  className={`rounded-lg border p-4 ${
                    isAdminComment
                      ? 'border-blue-100 bg-blue-50/40'
                      : 'border-slate-200 bg-white'
                  }`}
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-sm font-semibold text-slate-900">
                        {comment.userName || 'User'}
                      </span>
                      {comment.userRole && (
                        <span
                          className={`inline-flex items-center rounded-full px-2 py-0.5 text-xs font-medium ring-1 ring-inset ${getRoleBadgeClasses(
                            comment.userRole,
                          )}`}
                        >
                          {comment.userRole}
                        </span>
                      )}
                    </div>
                    <time
                      dateTime={comment.createdAt}
                      className="text-xs text-slate-500"
                    >
                      {formatTimestamp(comment.createdAt)}
                    </time>
                  </div>
                  <p className="mt-2 whitespace-pre-wrap break-words text-sm leading-relaxed text-slate-700">
                    {comment.content}
                  </p>
                </li>
              );
            })}
          </ul>
        )}

        <form onSubmit={handleSubmit} noValidate className="space-y-3 border-t border-slate-100 pt-5">
          {showBannerError && (
            <ErrorMessage message={submitError} onDismiss={onClearSubmitError} />
          )}

          <div>
            <label
              htmlFor="request-comment-input"
              className="block text-xs font-semibold uppercase tracking-wide text-slate-500"
            >
              Add a Comment
            </label>
            <textarea
              id="request-comment-input"
              rows={3}
              value={content}
              maxLength={MAX_COMMENT_LENGTH}
              disabled={submitting}
              onChange={handleChange}
              placeholder="Write an update or question about this request..."
              aria-invalid={Boolean(fieldError)}
              aria-describedby={fieldError ? 'request-comment-error' : undefined}
              className={`mt-2 w-full rounded-md border px-3 py-2 text-sm text-slate-700 shadow-sm placeholder:text-slate-400 focus:outline-none focus:ring-2 disabled:cursor-not-allowed disabled:bg-slate-50 disabled:opacity-70 ${
                fieldError
                  ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                  : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
              }`}
            />
            <div className="mt-1.5 flex items-center justify-between gap-2">
              {fieldError ? (
                <p id="request-comment-error" role="alert" className="text-xs font-medium text-red-600">
                  {fieldError}
                </p>
              ) : (
                <span />
              )}
              <span className="text-xs text-slate-400">
                {content.length}/{MAX_COMMENT_LENGTH}
              </span>
            </div>
          </div>

          <div className="flex justify-end">
            <button
              type="submit"
              disabled={submitting}
              className="inline-flex items-center gap-1.5 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm transition-colors hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:cursor-not-allowed disabled:bg-blue-400"
            >
              {submitting ? (
                <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />
              ) : (
                <Send className="h-4 w-4" aria-hidden="true" />
              )}
              {submitting ? 'Posting...' : 'Post Comment'}
            </button>
          </div>
        </form>
      </div>
    </section>
  );
}
