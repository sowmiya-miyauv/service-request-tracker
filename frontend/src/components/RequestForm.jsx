import { useEffect, useState } from 'react';
import { Loader2, RefreshCw, X } from 'lucide-react';

const MAX_TITLE_LENGTH = 150;
const MAX_DESCRIPTION_LENGTH = 2000;
const VALID_PRIORITIES = ['Low', 'Medium', 'High'];

export default function RequestForm({
  onSubmit,
  onCancel,
  submitting,
  serverError,
  serverFieldErrors,
  categories = [],
  categoriesLoading = false,
  categoriesError = null,
  onRetryCategories,
}) {
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [priority, setPriority] = useState('Medium');
  const [categoryId, setCategoryId] = useState('');
  const [localErrors, setLocalErrors] = useState({});

  useEffect(() => {
    if (serverFieldErrors && Object.keys(serverFieldErrors).length > 0) {
      setLocalErrors(serverFieldErrors);
    }
  }, [serverFieldErrors]);

  const validate = () => {
    const errors = {};
    const trimmedTitle = title.trim();
    const trimmedDescription = description.trim();

    if (!trimmedTitle) {
      errors.title = 'Title is required.';
    } else if (trimmedTitle.length > MAX_TITLE_LENGTH) {
      errors.title = `Title cannot exceed ${MAX_TITLE_LENGTH} characters.`;
    }

    if (!trimmedDescription) {
      errors.description = 'Description is required.';
    } else if (trimmedDescription.length > MAX_DESCRIPTION_LENGTH) {
      errors.description = `Description cannot exceed ${MAX_DESCRIPTION_LENGTH} characters.`;
    }

    if (!VALID_PRIORITIES.includes(priority)) {
      errors.priority = 'Priority must be Low, Medium or High.';
    }

    if (!categoryId) {
      errors.categoryId = 'Please select a category.';
    }

    return errors;
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    if (submitting) return;

    const errors = validate();
    if (Object.keys(errors).length > 0) {
      setLocalErrors(errors);
      return;
    }

    setLocalErrors({});

    const succeeded = await onSubmit({
      title: title.trim(),
      description: description.trim(),
      priority,
      categoryId: Number(categoryId),
    });

    if (succeeded) {
      setTitle('');
      setDescription('');
      setPriority('Medium');
      setCategoryId('');
      setLocalErrors({});
    }
  };

  const clearFieldError = (field) => {
    if (localErrors[field]) {
      setLocalErrors((prev) => {
        const next = { ...prev };
        delete next[field];
        return next;
      });
    }
  };

  const fieldErrorMessage = (field) => localErrors[field] || serverFieldErrors?.[field] || null;
  const showGenericServerError =
    serverError && (!serverFieldErrors || Object.keys(serverFieldErrors).length === 0);

  return (
    <section
      aria-labelledby="create-request-heading"
      className="rounded-lg border border-slate-200 bg-white p-5 shadow-sm sm:p-6"
    >
      <div className="mb-4 flex items-center justify-between border-b border-slate-100 pb-3">
        <div>
          <h2 id="create-request-heading" className="text-base font-semibold text-slate-900">
            Create Service Request
          </h2>
          <p className="mt-0.5 text-xs text-slate-500">
            New requests are automatically assigned the <span className="font-medium">Open</span>{' '}
            status.
          </p>
        </div>

        <button
          type="button"
          onClick={onCancel}
          disabled={submitting}
          aria-label="Close request form"
          className="rounded-md p-1.5 text-slate-400 hover:bg-slate-100 hover:text-slate-600 disabled:opacity-50"
        >
          <X className="h-4 w-4" aria-hidden="true" />
        </button>
      </div>

      {showGenericServerError && (
        <div
          role="alert"
          className="mb-4 rounded-md border border-red-200 bg-red-50 px-3.5 py-2.5 text-sm text-red-700"
        >
          {serverError}
        </div>
      )}

      <form onSubmit={handleSubmit} noValidate className="space-y-4">
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-4">
          <div className="sm:col-span-2">
            <div className="flex items-center justify-between">
              <label htmlFor="request-title" className="block text-sm font-medium text-slate-700">
                Title <span className="text-red-500">*</span>
              </label>
              <span className="text-xs text-slate-400 tabular-nums">
                {title.length} / {MAX_TITLE_LENGTH}
              </span>
            </div>
            <input
              id="request-title"
              name="title"
              type="text"
              maxLength={MAX_TITLE_LENGTH}
              value={title}
              disabled={submitting}
              onChange={(e) => {
                setTitle(e.target.value);
                clearFieldError('title');
              }}
              placeholder="e.g., Laptop not turning on"
              aria-invalid={Boolean(fieldErrorMessage('title'))}
              aria-describedby={fieldErrorMessage('title') ? 'request-title-error' : undefined}
              className={`mt-1 block w-full rounded-md border px-3 py-2 text-sm shadow-sm placeholder:text-slate-400 focus:outline-none focus:ring-2 disabled:bg-slate-50 ${
                fieldErrorMessage('title')
                  ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                  : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
              }`}
            />
            {fieldErrorMessage('title') && (
              <p id="request-title-error" className="mt-1 text-xs text-red-600">
                {fieldErrorMessage('title')}
              </p>
            )}
          </div>

          <div>
            <label htmlFor="request-category" className="block text-sm font-medium text-slate-700">
              Category <span className="text-red-500">*</span>
            </label>
            <select
              id="request-category"
              name="categoryId"
              value={categoryId}
              disabled={submitting || categoriesLoading}
              onChange={(e) => {
                setCategoryId(e.target.value);
                clearFieldError('categoryId');
              }}
              aria-invalid={Boolean(fieldErrorMessage('categoryId'))}
              aria-describedby={
                fieldErrorMessage('categoryId') ? 'request-category-error' : undefined
              }
              className={`mt-1 block w-full rounded-md border bg-white px-3 py-2 text-sm shadow-sm focus:outline-none focus:ring-2 disabled:bg-slate-50 ${
                fieldErrorMessage('categoryId')
                  ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                  : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
              }`}
            >
              <option value="">
                {categoriesLoading ? 'Loading categories...' : 'Select category'}
              </option>
              {categories.map((cat) => (
                <option key={cat.id} value={cat.id}>
                  {cat.name}
                </option>
              ))}
            </select>
            {categoriesError && (
              <div className="mt-1 flex items-center gap-2 text-xs text-red-600">
                <span>{categoriesError}</span>
                {onRetryCategories && (
                  <button
                    type="button"
                    onClick={onRetryCategories}
                    className="inline-flex items-center gap-1 font-medium underline hover:text-red-800"
                  >
                    <RefreshCw className="h-3 w-3" aria-hidden="true" />
                    Retry
                  </button>
                )}
              </div>
            )}
            {!categoriesError && fieldErrorMessage('categoryId') && (
              <p id="request-category-error" className="mt-1 text-xs text-red-600">
                {fieldErrorMessage('categoryId')}
              </p>
            )}
          </div>

          <div>
            <label htmlFor="request-priority" className="block text-sm font-medium text-slate-700">
              Priority <span className="text-red-500">*</span>
            </label>
            <select
              id="request-priority"
              name="priority"
              value={priority}
              disabled={submitting}
              onChange={(e) => {
                setPriority(e.target.value);
                clearFieldError('priority');
              }}
              aria-invalid={Boolean(fieldErrorMessage('priority'))}
              aria-describedby={
                fieldErrorMessage('priority') ? 'request-priority-error' : undefined
              }
              className={`mt-1 block w-full rounded-md border bg-white px-3 py-2 text-sm shadow-sm focus:outline-none focus:ring-2 disabled:bg-slate-50 ${
                fieldErrorMessage('priority')
                  ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                  : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
              }`}
            >
              {VALID_PRIORITIES.map((option) => (
                <option key={option} value={option}>
                  {option}
                </option>
              ))}
            </select>
            {fieldErrorMessage('priority') && (
              <p id="request-priority-error" className="mt-1 text-xs text-red-600">
                {fieldErrorMessage('priority')}
              </p>
            )}
          </div>
        </div>

        <div>
          <div className="flex items-center justify-between">
            <label
              htmlFor="request-description"
              className="block text-sm font-medium text-slate-700"
            >
              Description <span className="text-red-500">*</span>
            </label>
            <span className="text-xs text-slate-400 tabular-nums">
              {description.length} / {MAX_DESCRIPTION_LENGTH}
            </span>
          </div>
          <textarea
            id="request-description"
            name="description"
            rows={3}
            maxLength={MAX_DESCRIPTION_LENGTH}
            value={description}
            disabled={submitting}
            onChange={(e) => {
              setDescription(e.target.value);
              clearFieldError('description');
            }}
            placeholder="Describe the issue or access request with relevant details..."
            aria-invalid={Boolean(fieldErrorMessage('description'))}
            aria-describedby={
              fieldErrorMessage('description') ? 'request-description-error' : undefined
            }
            className={`mt-1 block w-full rounded-md border px-3 py-2 text-sm shadow-sm placeholder:text-slate-400 focus:outline-none focus:ring-2 disabled:bg-slate-50 ${
              fieldErrorMessage('description')
                ? 'border-red-300 focus:border-red-500 focus:ring-red-200'
                : 'border-slate-300 focus:border-blue-500 focus:ring-blue-200'
            }`}
          />
          {fieldErrorMessage('description') && (
            <p id="request-description-error" className="mt-1 text-xs text-red-600">
              {fieldErrorMessage('description')}
            </p>
          )}
        </div>

        <div className="flex items-center justify-end gap-2.5 pt-2">
          <button
            type="button"
            onClick={onCancel}
            disabled={submitting}
            className="rounded-md border border-slate-300 bg-white px-4 py-2 text-sm font-medium text-slate-700 shadow-sm hover:bg-slate-50 focus:outline-none focus:ring-2 focus:ring-slate-300 disabled:opacity-50"
          >
            Cancel
          </button>
          <button
            type="submit"
            disabled={submitting || categoriesLoading || Boolean(categoriesError)}
            className="inline-flex items-center gap-2 rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white shadow-sm hover:bg-blue-700 focus:outline-none focus:ring-2 focus:ring-blue-500 focus:ring-offset-2 disabled:cursor-not-allowed disabled:bg-blue-400"
          >
            {submitting && <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" />}
            {submitting ? 'Submitting...' : 'Submit Request'}
          </button>
        </div>
      </form>
    </section>
  );
}
